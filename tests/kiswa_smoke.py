import re, sys, uuid, http.cookiejar, urllib.request, urllib.parse, urllib.error
B = sys.argv[1]
# Optional: the app's database file, for checks that need a hold to run out (they move its end into the past).
DB = sys.argv[2] if len(sys.argv) > 2 else None
fails = 0
seen = []  # every page the checks load, for the icon check at the end
def check(name, cond):
    global fails
    print(("PASS " if cond else "FAIL ") + name); fails += 0 if cond else 1

class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *a, **k): return None

class Client:
    def __init__(self):
        self.cj = http.cookiejar.CookieJar()
        self.op = urllib.request.build_opener(urllib.request.ProxyHandler({}), urllib.request.HTTPCookieProcessor(self.cj))
    def get(self, p):
        try:
            r = self.op.open(B + p); h = r.read().decode(errors="replace"); seen.append(h); return r.status, r.geturl(), h
        except urllib.error.HTTPError as e: return e.code, p, ""
    def token(self, p):
        _, _, h = self.get(p)
        return re.search(r'name="__RequestVerificationToken" type="hidden" value="([^"]+)"', h).group(1)
    def post(self, p, data, page=None, files=None):
        data = dict(data); data["__RequestVerificationToken"] = self.token(page or p)
        if files:
            bnd = uuid.uuid4().hex; body = b""
            for k, v in data.items():
                for vv in (v if isinstance(v, list) else [v]):
                    body += f'--{bnd}\r\nContent-Disposition: form-data; name="{k}"\r\n\r\n{vv}\r\n'.encode()
            for k, (fn, content) in files.items():
                body += f'--{bnd}\r\nContent-Disposition: form-data; name="{k}"; filename="{fn}"\r\nContent-Type: application/octet-stream\r\n\r\n'.encode() + content + b"\r\n"
            body += f"--{bnd}--\r\n".encode()
            req = urllib.request.Request(B + p, body, {"Content-Type": f"multipart/form-data; boundary={bnd}"})
        else:
            req = urllib.request.Request(B + p, urllib.parse.urlencode(data, doseq=True).encode())
        try:
            r = self.op.open(req); h = r.read().decode(errors="replace"); seen.append(h); return r.status, r.geturl(), h
        except urllib.error.HTTPError as e: return e.code, p, ""
    def login(self, code, pw="kiswa2026"):
        return self.post("/Login", {"code": code, "password": pw, "returnUrl": ""})

PNG = b"\x89PNG\r\n\x1a\n" + b"0" * 100
def items_of(h):
    return re.findall(r'name="ItemIds" value="(\d+)"', h)
def store_id(h, code_name):
    m = re.search(r'<option value="(\d+)"[^>]*>[^<]*' + code_name, h); return m.group(1) if m else None
def pledge_code(h):
    m = re.search(r'class="pledge-code"[^>]*>\s*(KS-[A-Z0-9]+)', h); return m.group(1) if m else None
arabic = re.compile(r'[؀-ۿ]')
def arabic_left(h):
    body = re.sub(r'<script.*?</script>', '', h, flags=re.S)
    return [m for m in re.findall(r'>[^<]*<', body) if arabic.search(m) and "العربية" not in m and "كسوة" not in m]

# ---------- Arabic, donor side ----------
d1, d2 = Client(), Client()
s, _, h = d1.get("/"); check("home is Arabic RTL", 'dir="rtl"' in h and "اكسُ" in h)
s, _, h = d1.get("/Children"); check("children list hides complete K-0001", "K-0006" in h and "K-0001" not in h)
s, _, h = d1.get("/Children?complete=true"); check("show completed includes K-0001", "K-0001" in h)
s, _, h = d1.get("/Child/K-0006"); ids = items_of(h)
check("K-0006 has open pieces", len(ids) >= 3)
s3 = store_id(h, "بيت الطفل"); s2 = store_id(h, "الخطوة")
check("stores listed in form", s3 is not None and s2 is not None)

s, u, h = d1.post("/Child/K-0006", {"Scope": "some", "ItemIds": [ids[0]], "Method": "Self", "DonorName": "", "DonorPhone": "x"})
check("validation: name and phone", "/Child/" in u and "اسمك" in h and s == 200 and "/p/" not in u)
s, u, h = d1.post("/Child/K-0006", {"Scope": "some", "ItemIds": [ids[0]], "Method": "Self", "DonorName": "متبرع اختبار", "DonorPhone": "3135550001"})
self_url = urllib.parse.urlparse(u).path; self_code = pledge_code(h)
check("self pledge created and tracked", "/p/" in u and self_code is not None)
check("donor page shows the warm reminder", "reminder-card" in h and "نتظر" in h and "ذكّرني في تقويمي" in h)
s, _, h = d1.get(self_url + "/reminder"); r = __import__("json").loads(h)
check("reminder JSON is due and gentle", r["due"] and "نتظر" in r["body"] and "فرحت" in r["body"] and r["url"] == self_url)
s, _, h = d1.get(self_url + "/reminder.ics")
check("calendar reminder has alarms", "BEGIN:VCALENDAR" in h and h.count("BEGIN:VALARM") == 2 and self_url in h)
s, _, h = d1.get("/p/unknown-token/reminder"); check("unknown pledge has no reminder", s == 404)
s, u, h = d2.post("/Child/K-0006", {"Scope": "some", "ItemIds": [ids[0]], "Method": "Self", "DonorName": "متبرع ثان", "DonorPhone": "3135550002"})
check("no duplicate: same piece can't be reserved twice", "/p/" not in u)
s, u, h = d2.post("/Child/K-0006", {"Scope": "all", "Method": "Store", "StoreId": s2, "DonorName": "متبرع ثان", "DonorPhone": "3135550002"})
check("store that doesn't sell the type is refused", "/p/" not in u)
s, u, h = d2.post("/Child/K-0006", {"Scope": "all", "Method": "Store", "StoreId": s3, "DonorName": "متبرع ثان", "DonorPhone": "3135550002"})
store_url = urllib.parse.urlparse(u).path; store_code = pledge_code(h)
check("full sponsorship via store takes the rest", "/p/" in u and store_code is not None)
s, _, h = d1.get("/Child/K-0006"); check("child now has no open pieces", items_of(h) == [])

s, _, h = d1.post(self_url, {"total": "9"}, files={"file": ("a.txt", b"hello")}, page=self_url) if False else (0, 0, "")
s, _, h = d1.post(self_url + "?handler=Invoice", {"total": "9"}, page=self_url, files={"file": ("a.txt", b"hello")})
check("invoice: wrong type refused", "JPG" in h)
s, _, h = d1.post(self_url + "?handler=Invoice", {"total": "9"}, page=self_url, files={"file": ("a.png", b"not a png")})
check("invoice: fake png refused", "لا يطابق" in h)
s, _, h = d1.post(self_url + "?handler=Invoice", {"total": "9.5"}, page=self_url, files={"file": ("a.png", PNG)})
check("invoice: real png accepted", "وصلت الفاتورة" in h)

# ---------- auth scoping ----------
anon = Client()
s, u, _ = anon.get("/Charity/Index"); check("anonymous sent to login from charity", "/Login" in u)
s, u, _ = anon.get("/Store/Index"); check("anonymous sent to login from store", "/Login" in u)
bad = Client(); s, u, h = bad.login("C1", "wrong"); check("wrong password refused", "/Login" in u and "/Charity" not in u)

# which charity owns K-0006?
c = Client(); c.login("C1"); s, _, h = c.get("/Charity/Pledges")
other = Client()
if self_code not in h:
    c = Client(); c.login("C2"); s, _, h = c.get("/Charity/Pledges"); other.login("C1")
else:
    other.login("C2")
check("charity sees both pledges", self_code in h and store_code in h)
pid = lambda code, html: re.search(r'href="/Charity/Pledge/(\d+)"[^>]*>' + code, html).group(1)
self_pid, store_pid = pid(self_code, h), pid(store_code, h)
s, _, _ = other.get(f"/Charity/Pledge/{self_pid}"); check("other charity can't open the pledge", s == 404)
s, u, _ = c.get("/Store/Index"); check("charity can't open store pages", "/Store/Index" not in u or s != 200)

# ---------- store side ----------
st = Client(); s, u, h = st.login("S3"); s, _, h = st.get("/Store/Index")
check("store sees its order with donor phone", store_code in h and "3135550002" in h)
oid = re.search(r'href="/Store/Order/(\d+)"[^>]*>' + store_code, h).group(1)
s1 = Client(); s1.login("S1"); s, _, _ = s1.get(f"/Store/Order/{oid}"); check("other store can't open the order", s == 404)
s, _, h = st.post(f"/Store/Order/{oid}?handler=Sent", {"total": ""}, page=f"/Store/Order/{oid}", files={"file": ("i.png", PNG)})
check("store must give invoice total", "مجموع" in h and "سُجّل الإرسال" not in h)
s, _, h = st.post(f"/Store/Order/{oid}?handler=Sent", {"total": "42.75"}, page=f"/Store/Order/{oid}", files={"file": ("i.png", PNG)})
check("store marks sent with invoice", "سُجّل الإرسال" in h)
s, _, h = st.get(f"/Store/Order/{oid}?handler=Invoice"); check("store can open its invoice", s == 200)

# ---------- charity inspection ----------
s, _, h = c.get(f"/Charity/Pledge/{store_pid}")
store_items = re.findall(r'name="itemId" value="(\d+)"', h)
check("sent pieces ready to check", len(store_items) >= 2)
s, _, h = c.get(f"/Charity/Pledge/{store_pid}?handler=Invoice"); check("charity opens store invoice", s == 200)
s, _, h = other.get(f"/Charity/Pledge/{store_pid}?handler=Invoice"); check("other charity can't open invoice", s == 404)
s, _, h = c.get(f"/Charity/Pledge/{store_pid}")
check("store order asks only to confirm receipt", "استلمناها" in h and 'name="isNew"' not in h and 'name="sizeOk"' not in h)
s, _, h = c.post(f"/Charity/Pledge/{store_pid}?handler=Inspect", {"itemId": store_items[0], "isNew": "true", "sizeOk": "true", "invoiceOk": "true"}, page=f"/Charity/Pledge/{store_pid}")
check("store pieces don't use the new, size and invoice check", "لا يمكن فحص" in h)
s, _, h = c.post(f"/Charity/Pledge/{store_pid}?handler=Problem", {"itemId": store_items[0], "reason": ""}, page=f"/Charity/Pledge/{store_pid}")
check("problem needs a reason", "ما المشكلة" in h)
s, _, h = c.post(f"/Charity/Pledge/{store_pid}?handler=Problem", {"itemId": store_items[0], "reason": "وصلت ممزقة"}, page=f"/Charity/Pledge/{store_pid}")
check("problem with a store piece recorded", "سُجّلت المشكلة" in h)
s, _, h = c.post(f"/Charity/Pledge/{store_pid}?handler=Receive", {}, page=f"/Charity/Pledge/{store_pid}")
check("rest of the store order received at once", ("قُبلت القطعة" in h or "سُجّل استلام" in h) and "وصلت ممزقة" in h)
s, _, h = d2.get(store_url); check("donor sees the problem", "وصلت ممزقة" in h)
s, _, h = c.get(f"/Charity/Pledge/{self_pid}"); sid = re.findall(r'name="itemId" value="(\d+)"', h)
check("self piece with invoice can be checked", len(sid) == 1)
s, _, h = c.post(f"/Charity/Pledge/{self_pid}?handler=Inspect", {"itemId": sid[0], "isNew": "true", "sizeOk": "true", "invoiceOk": "true"}, page=f"/Charity/Pledge/{self_pid}")
check("self piece accepted, child not complete yet", "قُبلت القطعة" in h and "اكتملت كسوة" not in h)
s, _, h = c.post(f"/Charity/Pledge/{store_pid}?handler=Receive", {"itemId": store_items[0]}, page=f"/Charity/Pledge/{store_pid}")
check("exchanged piece accepted and child complete", "اكتملت كسوة الطفل K-0006" in h)
s, _, h = d1.get("/Children"); check("completed child leaves the list", "K-0006" not in h)

# ---------- money pledge ----------
cm = Client(); cm.login("C2"); s, _, h = cm.get("/Charity/Index")
m = re.search(r'href="/Charity/Pledge/(\d+)"', h.split("MoneyToCollect")[-1] if "MoneyToCollect" in h else h)
s, _, hp = cm.get("/Charity/Pledges"); money_ids = re.findall(r'href="/Charity/Pledge/(\d+)"', hp)
mp = None; ph = ""
for i in money_ids:
    s, _, ph = cm.get(f"/Charity/Pledge/{i}")
    if "handler=Money" in ph: mp = i; break
check("money pledge waits for money", mp is not None and 'name="itemId"' not in ph)
s, _, h = cm.post(f"/Charity/Pledge/{mp}?handler=Money", {}, page=f"/Charity/Pledge/{mp}")
check("money received unlocks checks", "سُجّل استلام المبلغ" in h and 'name="itemId"' in h)

# ---------- cancel ----------
s, _, h = d1.get("/Child/K-0007"); k7 = items_of(h)
s, u, h = d1.post("/Child/K-0007", {"Scope": "some", "ItemIds": k7[:1], "Method": "Self", "DonorName": "Test", "DonorPhone": "3135550003"})
cu = urllib.parse.urlparse(u).path
s, _, h = d1.post(cu + "?handler=Cancel", {}, page=cu); check("cancel releases the piece", "عادت متاحة" in h)
s, _, h = d1.get("/Child/K-0007"); check("released piece open again", k7[0] in items_of(h))

# ---------- charity registers a child ----------
ck = Client(); ck.login("C1")
s, _, h = ck.get("/Charity/Kids"); drive_c1 = re.search(r'name="driveId">\s*<option value="(\d+)"', h).group(1)
check("register form lists the open campaign with its dates", "كسوة الشتاء (" in h)
s, _, h = ck.post("/Charity/Kids?handler=Add", {"gender": "Girl", "age": "", "driveId": drive_c1}, page="/Charity/Kids")
check("register needs age and pieces", "اختر الفئة العمرية" in h)
s, _, h = ck.post("/Charity/Kids?handler=Add", {"gender": "Girl", "age": "8-10", "driveId": "999", "types": ["jacket"], "sizes[jacket]": "9Y"}, page="/Charity/Kids")
check("register needs a campaign of this charity", "اختر حملة مفتوحة" in h)
reg = {"gender": "Girl", "age": "8-10", "driveId": drive_c1, "note": "File 77"}
s, u, h = ck.post("/Charity/Kids?handler=Add", {**reg, "types": ["jacket"], "sizes[jacket]": "9Y", "height": "500"}, page="/Charity/Kids")
check("register checks the height", "الطول بالسنتيمتر" in h and "/Charity/Kid/" not in u)
reg.update({"height": "131", "weight": "27.5", "publicNote": "تحب الأحمر"})
s, u, h = ck.post("/Charity/Kids?handler=Add", {**reg, "types": ["jacket", "shoes"], "sizes[jacket]": "9Y"}, page="/Charity/Kids")
check("register needs a size for every piece", "اكتب مقاس كل قطعة" in h and "حذاء" in h and "/Charity/Kid/" not in u)
s, u, h = ck.post("/Charity/Kids?handler=Add", {**reg, "types": ["jacket", "other"], "sizes[jacket]": "9Y", "sizes[other]": "M"}, page="/Charity/Kids")
check("Other needs the piece's name", "اسم القطعة" in h and "/Charity/Kid/" not in u)
s, u, h = ck.post("/Charity/Kids?handler=Add", {**reg, "types": ["jacket", "shoes", "other"], "sizes[jacket]": "9Y", "sizes[shoes]": "EU 32", "sizes[other]": "M", "otherName": "قبعة صوف"}, page="/Charity/Kids")
m = re.search(r'/Charity/Kid/(\d+)', u + h); check("child registered with code K-0009", "K-0009" in h and m is not None)
check("Other piece saved with its name and size", "قبعة صوف" in h and ">M<" in h)
kid = m.group(1)
s, _, h = ck.post(f"/Charity/Kid/{kid}?handler=AddItem", {"type": "socks", "size": "", "notes": "", "price": ""}, page=f"/Charity/Kid/{kid}")
check("added piece needs a size", "اكتب مقاس القطعة" in h and "جوارب" not in h.split("<form")[0])
s, _, h = ck.post(f"/Charity/Kid/{kid}?handler=AddItem", {"type": "socks", "size": "EU 32", "notes": "", "price": ""}, page=f"/Charity/Kid/{kid}")
check("piece added with its size", "جوارب" in h.split('id="add-piece"')[0] and "اكتب مقاس" not in h)
s, _, h = ck.post(f"/Charity/Kid/{kid}?handler=AddItem", {"type": "other", "customName": "", "size": "S", "notes": "", "price": ""}, page=f"/Charity/Kid/{kid}")
check("added Other needs a name", "اسم القطعة عند اختيار" in h)
s, _, h = ck.post(f"/Charity/Kid/{kid}?handler=AddItem", {"type": "other", "customName": "حقيبة مدرسية", "size": "-", "notes": "", "price": "12"}, page=f"/Charity/Kid/{kid}")
check("added Other shows its name", "حقيبة مدرسية" in h)
s, _, h = anon.get("/Child/K-0009"); check("donors see the new child without the private note", "K-0009" in h and "File 77" not in h and len(items_of(h)) == 5 and "قبعة صوف" in h and "حقيبة مدرسية" in h)
check("donors see height, weight and notes", "131 cm" in h and "27.5 kg" in h and "تحب الأحمر" in h)
check("donors see the charity's phone to reach it", 'href="tel:313-555-0101"' in h and "wa.me/13135550101" in h)
s, _, h = c.get(f"/Charity/Kid/{kid}"); check("other charity can't open the child", s == 404)
s, _, h = ck.get("/Charity/Kids"); check("register form has no child size fields", 'name="shirt"' not in h and 'name="pants"' not in h and 'name="shoe"' not in h and 'name="sizes[shirt]"' in h)

# ---------- inventory between store and charity ----------
s, u, _ = Client().get("/Store/Inventory"); check("anonymous sent to login from inventory", "/Login" in u)
s, _, h = st.get("/Store/Inventory")
check("store inventory lists the order, child and invoice", s == 200 and store_code in h and "K-0006" in h and "42.75" in h and "inventory_2" in h)
check("store inventory shows accepted and rejected pieces", "استُلمت وقُبلت" in h and "لم تُقبل" in h)
s, _, h = s1.get("/Store/Inventory"); check("other store's inventory doesn't show the order", store_code not in h)
s, _, h = c.get("/Charity/Inventory")
check("charity inventory lists the same order and store", s == 200 and store_code in h and "بيت الطفل" in h and "42.75" in h)
sid3 = re.search(r'<option value="(\d+)"[^>]*>S3', h)
if sid3:
    s, _, h2 = c.get(f"/Charity/Inventory?with={sid3.group(1)}"); check("charity filters inventory by store", store_code in h2 and "S1 ·" not in h2.split("<table")[-1])
else:
    check("charity inventory has the store", "S3" in h)
s, _, h = other.get("/Charity/Inventory"); check("other charity's inventory doesn't show the order", store_code not in h)
s, u, _ = c.get("/Store/Inventory"); check("charity can't open store inventory", "/Store/Inventory" not in u or s != 200)

# ---------- English ----------
e = Client()
s, u, h = e.get("/lang/en?back=/Children"); check("switch returns to same page", u.endswith("/Children"))
check("English is LTR", 'dir="ltr"' in h and 'lang="en"' in h)
s, u, _ = e.get("/lang/en?back=https://example.com"); check("switch never leaves the site", u.startswith(B))
for p in ["/", "/Children", "/Child/K-0002", "/Child/K-0003", "/Stores", "/Login"]:
    s, _, h = e.get(p); left = [x for x in arabic_left(h) if "قبعة" not in x and "حقيبة" not in x and "تحب" not in x]  # text typed in Arabic is data
    check(f"no Arabic left on {p}", not left)
    if left: print("   ", left[:5])
s, _, h = e.post("/Child/K-0007", {"Scope": "some", "ItemIds": k7[:1], "Method": "Self", "DonorName": "", "DonorPhone": ""})
check("English validation", "name" in h.lower() and not arabic_left(h))
e.login("C1")
for p in ["/Charity/Index", "/Charity/Kids", "/Charity/Pledges", f"/Charity/Pledge/{mp}", "/Charity/Inventory", f"/Charity/Kid/{kid}", "/Charity/Campaigns", "/Charity/Report", "/Password"]:
    s, _, h = e.get(p); left = [x for x in arabic_left(h) if "قبعة" not in x and "حقيبة" not in x and "تحب" not in x and "File" not in x]  # piece names typed in Arabic are data
    check(f"no Arabic left on {p}", not left)
    if left: print("   ", left[:5])
es = Client(); es.get("/lang/en?back=/"); es.login("S3")
for p in ["/Store/Index", f"/Store/Order/{oid}", "/Store/Inventory"]:
    s, _, h = es.get(p); left = [x for x in arabic_left(h) if "متبرع" not in x]  # donor names typed in Arabic are data
    check(f"no Arabic interface left on {p}", not left)
    if left: print("   ", left[:5])
s, _, h = e.get("/"); check("home counts completed children", re.search(r'>\s*2\s*/\s*\d+\s*<', h) is not None)
s, _, _ = e.get("/Impact"); check("impact page removed", s == 404)
check("impact link removed", "/Impact" not in h)
# ---------- Platform admin ----------
s, u, _ = Client().get("/Admin/Index"); check("anonymous sent to login from admin", "/Login" in u)
s, u, _ = Client().login("ADMIN", "wrong"); check("wrong admin password refused", "/Admin" not in u)
cc = Client(); cc.login("C1"); s, u, _ = cc.get("/Admin/Index"); check("charity can't open admin", "/Admin/Index" not in u or s != 200)
ad = Client(); s, u, h = ad.login("admin")
check("admin lands on the admin dashboard", "/Admin" in u and "C1" in h and "C2" in h and "S3" in h and "K-0006" in h)
ad.get("/lang/en?back=/"); s, _, h = ad.get("/Admin/Index")
left = [x for x in arabic_left(h) if "متبرع" not in x and "مجموعة" not in x]
check("no Arabic interface left on /Admin/Index", s == 200 and not left)
if left: print("   ", left[:5])
# ---------- SaaS: separate control panel, admin adds charities and stores ----------
s, _, h = Client().get("/"); check("public home has no event badge", "BuildGood" not in h and "dash-shell" not in h)
s, _, h = ad.get("/Admin/Index"); check("admin panel uses the control panel shell", "dash-shell" in h and "app-header" not in h)
s, _, h = c.get("/Charity/Index"); check("charity panel uses the control panel shell", "dash-shell" in h)
ad.get("/lang/ar?back=/")
s, u, h = ad.post("/Admin/Charities", {"Name": "جمعية تجربة", "NameEn": "Test Society", "Area": "عمّان", "Password": "short"})
check("short password refused", "added=" not in u and "أحرف على الأقل" in h)  # not "C3" in h: the random form token can contain it
s, u, h = ad.post("/Admin/Charities", {"Name": "جمعية تجربة", "NameEn": "Test Society", "Area": "عمّان", "Password": "newpass123"})
check("charity needs a phone", "added=" not in u and "هاتف الجمعية" in h)
s, u, h = ad.post("/Admin/Charities", {"Name": "جمعية تجربة", "NameEn": "Test Society", "Area": "عمّان", "Phone": "3135550199", "Password": "newpass123"})
check("admin adds charity C3", "added=C3" in u and "جمعية تجربة" in h)
nc = Client(); s, u, h = nc.login("C3", "newpass123"); check("new charity can sign in", "/Charity" in u)
s, _, h = Client().get("/Stores"); check("stores show general categories, no sent count", "ستاتي" in h and "ولادي" in h and "طلبات أرسلها" not in h)
s, u, h = ad.post("/Admin/Stores", {"Name": "متجر تجربة", "Area": "إربد", "Phone": "3135550299", "Password": "newpass123", "Sells": ["shirt"]})
check("store needs a real category", "added=" not in u)
s, u, h = ad.post("/Admin/Stores", {"Name": "متجر تجربة", "Area": "إربد", "Password": "newpass123", "Sells": ["men", "women"]})
check("store needs a phone", "added=" not in u and "هاتف المتجر" in h)
s, u, h = ad.post("/Admin/Stores", {"Name": "متجر تجربة", "Area": "إربد", "Phone": "3135550299", "Password": "newpass123", "Sells": ["men", "women"]})
check("admin adds store S4", "added=S4" in u and "متجر تجربة" in h)
ns = Client(); s, u, h = ns.login("S4", "newpass123"); check("new store can sign in", "/Store" in u)
s, _, h = Client().get("/Stores"); check("new store shows to donors", "متجر تجربة" in h)
s, u, h = c.post("/Admin/Charities", {"Name": "x", "Area": "y", "Password": "newpass123"}, page="/Charity/Index")
check("charity can't add charities", "added=" not in u)

# ---------- store sells "other" ----------
s, u, h = ad.post("/Admin/Stores", {"Name": "مكتبة تجربة", "Area": "إربد", "Phone": "3135550298", "Password": "newpass123", "Sells": ["other"], "SellsOther": ""})
check("Other needs the store's words", "added=" not in u and "أخرى" in h)
s, u, h = ad.post("/Admin/Stores", {"Name": "مكتبة تجربة", "Area": "إربد", "Phone": "3135550298", "Password": "newpass123", "SellsOther": "حقائب مدرسية وقرطاسية"})
check("admin adds a store that sells other goods", "added=S5" in u and "حقائب مدرسية وقرطاسية" in h)
s, _, h = Client().get("/Stores"); check("donors see the store's own words", "حقائب مدرسية وقرطاسية" in h)
s, _, h = anon.get("/Child/K-0009"); s5 = store_id(h, "مكتبة تجربة")
bag = re.search(r'name="ItemIds" value="(\d+)"[^>]*/>\s*حقيبة مدرسية', h).group(1)
jacket = items_of(h)[0]
dx = Client()
s, u, h = dx.post("/Child/K-0009", {"Scope": "some", "ItemIds": [jacket], "Method": "Store", "StoreId": s5, "DonorName": "x", "DonorPhone": "3135550009"})
check("an other-goods store can't take a jacket", "/p/" not in u and "لا يبيع" in h)
s, u, h = dx.post("/Child/K-0009", {"Scope": "some", "ItemIds": [bag], "Method": "Store", "StoreId": s5, "DonorName": "x", "DonorPhone": "3135550009"})
check("an other-goods store can take an Other piece", "/p/" in u)
s4 = Client(); s4.login("S4", "newpass123")
s, _, h = s4.get("/Store/Index"); check("store sees what it sells", 'id="store-goods"' in h and 'value="men" checked' in h)
s, u, h = s4.post("/Store/Index?handler=Goods", {"Sells": ["other"], "SellsOther": "", "phone": "3135550299"}, page="/Store/Index")
check("store's Other needs words", "اكتب ما يبيعه" in h)
s, u, h = s4.post("/Store/Index?handler=Goods", {"Sells": ["boys"], "SellsOther": "ألعاب أطفال", "phone": "3135550299"}, page="/Store/Index")
check("store adds anything it sells", "saved=" in u and 'value="other" checked' in h and "ألعاب أطفال" in h)
s, _, h = Client().get("/Stores"); check("store's own goods show to donors", "ألعاب أطفال" in h)

# ---------- charity and donor reach each other ----------
s, _, h = c.get(f"/Charity/Pledge/{mp}"); check("charity can call the donor", 'id="donor-contact"' in h and 'href="tel:' in h)
s, _, h = d1.get(self_url); check("donor's pledge page shows the charity's phone", 'id="charity-contact"' in h and 'href="tel:973-555-0102' in h)

# ---------- campaigns: dated, never overlapping, holds end with the campaign ----------
import datetime
from zoneinfo import ZoneInfo
today = datetime.datetime.now(ZoneInfo("America/New_York")).date()
D = lambda n: (today + datetime.timedelta(days=n)).isoformat()
cb = Client(); cb.login("C2")
s, _, h = cb.get("/Charity/Campaigns"); now_id = re.findall(r'id="drive-(\d+)"', h)[0]
check("campaigns page lists the open campaign", "مفتوحة" in h)
s, u, h = cb.post("/Charity/Campaigns?handler=Add", {"kind": "Winter", "startsOn": D(10), "endsOn": D(50)}, page="/Charity/Campaigns")
check("overlapping campaign refused", "msg=added" not in u and "تتقاطع" in h)
s, u, h = cb.post("/Charity/Campaigns?handler=Add", {"kind": "Winter", "startsOn": D(60), "endsOn": D(50)}, page="/Charity/Campaigns")
check("last day before first day refused", "msg=added" not in u and "قبل تاريخ البداية" in h)
s, u, h = cb.post("/Charity/Campaigns?handler=Add", {"kind": "Winter", "startsOn": D(31), "endsOn": D(60)}, page="/Charity/Campaigns")
check("next campaign added", "msg=added" in u and "قادمة" in h)
next_id = [x for x in re.findall(r'id="drive-(\d+)"', h) if x != now_id][0]
s, u, h = cb.post(f"/Charity/Campaigns?handler=Save&id={next_id}", {"startsOn": D(20), "endsOn": D(60)}, page="/Charity/Campaigns")
check("moving dates onto another campaign refused", "msg=saved" not in u and "تتقاطع" in h)
s, _, h = other.post(f"/Charity/Campaigns?handler=Save&id={next_id}", {"startsOn": D(31), "endsOn": D(61)}, page="/Charity/Campaigns")
check("other charity can't change the campaign", s == 404)
s, _, h = cb.get("/Charity/Kids"); k7id = re.search(r'/Charity/Kid/(\d+)">K-0007', h).group(1)
s, u, h = cb.post(f"/Charity/Kid/{k7id}?handler=Info", {"height": "112", "weight": "19", "publicNote": "", "note": ""}, page=f"/Charity/Kid/{k7id}")
check("charity edits the child's height and weight", "msg=info" in u and 'value="112"' in h)
s, u, h = cb.post(f"/Charity/Kid/{k7id}?handler=Drive", {"driveId": next_id}, page=f"/Charity/Kid/{k7id}")
check("child starts the next campaign's clothing", "msg=drive" in u and "بدأت كسوة الحملة الجديدة" in h)
s, _, h = Client().get("/Children"); check("upcoming campaign's child hidden from donors", "K-0007" not in h and "K-0005" in h)
s, _, h = Client().get("/Child/K-0007"); check("upcoming campaign's child can't be taken on", 'id="campaign-closed"' in h and 'name="ItemIds"' not in h)
s, u, h = cb.post(f"/Charity/Campaigns?handler=Save&id={now_id}", {"startsOn": D(-15), "endsOn": D(0)}, page="/Charity/Campaigns")
check("campaign ends today", "msg=saved" in u)
s, _, h = Client().get("/Child/K-0005"); open5 = items_of(h)
check("hold note says the campaign ends today", "الحملة تنتهي في " + D(0) in h)
s, u, h = Client().post("/Child/K-0005", {"Scope": "some", "ItemIds": open5[:1], "Method": "Self", "DonorName": "y", "DonorPhone": "3135550010"})
check("hold ends with the campaign's last day", "/p/" in u and D(0) + " 11:59 PM" in h)
pid = re.search(r'/Charity/Pledge/(\d+)', cb.get("/Charity/Pledges")[2]).group(1)
s, _, h = cb.get(f"/Charity/Pledge/{pid}"); check("charity can WhatsApp a donor", "wa.me/131355" in h)

# ---------- charity dashboard: days left and donors to remind ----------
s, _, h = cb.get("/Charity/Index")
check("dashboard says the campaign's last day is today", 'id="campaign-left"' in h and "آخر يوم اليوم" in h)
check("dashboard lists donors whose deadline is close", 'id="due-soon"' in h and "K-0005" in h.split('id="due-soon"')[1].split("</div>\n}")[0] and "wa.me/131355" in h)

# ---------- campaign report ----------
s, _, h = cb.get(f"/Charity/Report?drive={now_id}")
check("report shows the campaign's numbers, children and open donors", s == 200 and 'id="report-summary"' in h and "K-0005" in h and 'id="report-open"' in h and "3135550010" in h)
s, _, h = cb.get(f"/Charity/Report?drive={now_id}&handler=Csv")
check("report downloads for Excel", h.startswith("\ufeff") and "K-0005" in h and "هاتف المتبرع" in h)
s, _, h = other.get(f"/Charity/Report?drive={now_id}"); check("other charity can't see the report", "K-0005" not in h and "3135550010" not in h)

# ---------- children list search ----------
s, _, h = ck.get("/Charity/Kids?q=9"); body = h.split('id="kids-filter"')[1]
check("search by number finds the child", "K-0009" in body and "K-0001" not in body)
s, _, h = ck.get("/Charity/Kids?state=complete"); body = h.split('id="kids-filter"')[1]
check("filter by complete", "K-0001" in body and "K-0002" not in body)
s, _, h = ck.get("/Charity/Kids?q=File%2077"); check("search by private note", "K-0009" in h.split('id="kids-filter"')[1])

# ---------- suggested sizes and the next campaign's clothing ----------
s, _, h = ck.get(f"/Charity/Kid/{kid}"); check("piece size suggested from the height", 'value="shirt" data-suggest="9Y"' in h and 'value="shoes" data-suggest=""' in h)
s, _, h = ck.get("/Charity/Kids"); check("register form suggests sizes from height", "data-by-height" in h and '"134","9Y"' in h)
s, _, h = ck.get("/Charity/Kids"); k1id = re.search(r'/Charity/Kid/(\d+)">K-0001', h).group(1)
s, _, h = ck.get(f"/Charity/Kid/{k1id}"); nxt = re.search(r'name="driveId"[^>]*>\s*<option value="(\d+)"', h).group(1)
s, u, h = ck.post(f"/Charity/Kid/{k1id}?handler=Drive", {"driveId": nxt, "copy": "true"}, page=f"/Charity/Kid/{k1id}")
table = h.split('id="kiswa-history"')[0]
check("next campaign copies the pieces one size up", "msg=drive" in u and ">10Y<" in table and ">EU 34<" in table and table.count('handler=Remove') == 4)
check("earlier campaign stays as history", 'id="kiswa-history"' in h)

# ---------- admin manages accounts ----------
s, _, h = ad.get("/Admin/Stores"); s4id = re.search(r'/Admin/EditStore/(\d+)">S4', h).group(1)
s, u, h = ad.post(f"/Admin/EditStore/{s4id}", {"name": "متجر تجربة", "area": "إربد", "phone": "3135550777", "Sells": ["men"], "SellsOther": ""})
check("admin edits a store", "msg=saved" in u and 'value="3135550777"' in h)
s, u, h = ad.post(f"/Admin/EditStore/{s4id}", {"name": "", "area": "إربد", "phone": "3135550777", "Sells": ["men"]})
check("edit checks the name", "msg=saved" not in u and "اكتب الاسم" in h)
s, u, h = ad.post(f"/Admin/EditStore/{s4id}?handler=Active", {"active": "false"}, page=f"/Admin/EditStore/{s4id}")
check("admin stops a store", "msg=off" in u)
s, u, h = s4.get("/Store/Index"); check("a stopped store's open session ends", "/Login" in u)
s, u, h = Client().login("S4", "newpass123"); check("a stopped store can't sign in", "/Store" not in u and 'id="account-stopped"' in h)
s, _, h = Client().get("/Stores"); check("a stopped store is hidden from donors", "متجر تجربة" not in h)
ad.post(f"/Admin/EditStore/{s4id}?handler=Active", {"active": "true"}, page=f"/Admin/EditStore/{s4id}")
s, u, h = Client().login("S4", "newpass123"); check("a restarted store signs in again", "/Store" in u)
s, u, h = ad.post(f"/Admin/EditStore/{s4id}?handler=Password", {"password": "short"}, page=f"/Admin/EditStore/{s4id}")
check("reset password needs 8 characters", "msg=password" not in u)
s, u, h = ad.post(f"/Admin/EditStore/{s4id}?handler=Password", {"password": "reset12345"}, page=f"/Admin/EditStore/{s4id}")
check("admin sets a new password", "msg=password" in u)
s, u, _ = Client().login("S4", "newpass123"); check("old password no longer works", "/Store" not in u)
s, u, _ = Client().login("S4", "reset12345"); check("new password works", "/Store" in u)
s, _, h = ad.get("/Admin/Charities"); c3id = re.search(r'/Admin/EditCharity/(\d+)">C3', h).group(1)
ad.post(f"/Admin/EditCharity/{c3id}?handler=Active", {"active": "false"}, page=f"/Admin/EditCharity/{c3id}")
s, u, h = Client().login("C3", "newpass123"); check("a stopped charity can't sign in", 'id="account-stopped"' in h)
s, _, h = Client().get("/Children"); check("a stopped charity is hidden from donors", "جمعية تجربة" not in h)
s, _, h = ad.get("/Admin/Charities"); check("admin sees the charity is stopped", "موقوفة" in h)

# ---------- a charity changes its own password ----------
pc, other_session = Client(), Client(); pc.login("C2"); other_session.login("C2")
s, u, h = pc.post("/Password", {"current": "wrong", "password": "brandnew123", "repeat": "brandnew123"})
check("change password needs the current one", "غير صحيحة" in h)
s, u, h = pc.post("/Password", {"current": "kiswa2026", "password": "brandnew123", "repeat": "different1"})
check("change password needs both to match", "غير متطابقتين" in h)
s, u, h = pc.post("/Password", {"current": "kiswa2026", "password": "brandnew123", "repeat": "brandnew123"})
check("charity changes its password and stays signed in", "saved=" in u and "تغيّرت كلمة المرور" in h)
s, u, _ = other_session.get("/Charity/Index"); check("its other sessions are signed out", "/Login" in u)
s, u, _ = Client().login("C2", "brandnew123"); check("the new password works", "/Charity" in u)
s, u, _ = Client().get("/Password"); check("password page needs sign-in", "/Login" in u)
s, u, _ = ad.get("/Password"); check("admin has no password page", "/Password" not in u or s != 200)

# ---------- regressions: logic bugs found in review ----------
s, u, h = ad.post("/Admin/Charities", {"Name": "س", "Area": "ع", "Phone": "-------", "Password": "newpass123"})
check("a phone needs digits", "added=" not in u)
s, u, h = Client().post("/Child/K-0002", {"Scope": "all", "Method": "Self", "DonorName": "z", "DonorPhone": "+ - - - - -"})
check("donor phone needs digits", "/p/" not in u)
s, _, h = ad.get("/Admin/Stores"); s5id = re.search(r'/Admin/EditStore/(\d+)">S5', h).group(1)
ad.post(f"/Admin/EditStore/{s5id}?handler=Password", {"password": "spaced123 "}, page=f"/Admin/EditStore/{s5id}")
s, u, _ = Client().login("S5", "spaced123 "); check("a password ending in a space works", "/Store" in u)
s, u, _ = Client().login("S5", "spaced123"); check("and must be typed with its space", "/Store" not in u)
# K-0008: the charity removes every piece; donors no longer see an empty card.
s, _, h = ck.get("/Charity/Kids"); k8 = re.search(r'/Charity/Kid/(\d+)">K-0008', h).group(1)
s, _, h = ck.get(f"/Charity/Kid/{k8}")
for iid in re.findall(r'name="itemId" value="(\d+)" />\s*<button class="btn btn-outline-secondary', h):
    ck.post(f"/Charity/Kid/{k8}?handler=Remove", {"itemId": iid}, page=f"/Charity/Kid/{k8}")
s, _, h = Client().get("/Children"); check("a child with no pieces isn't offered to donors", "K-0008" not in h and "K-0004" in h)
# K-0004 needs two pairs of socks: both are copied into the next campaign.
s, _, h = ck.get("/Charity/Kids"); k4 = re.search(r'/Charity/Kid/(\d+)">K-0004', h).group(1)
ck.post(f"/Charity/Kid/{k4}?handler=AddItem", {"type": "socks", "size": "EU 24", "notes": "", "price": ""}, page=f"/Charity/Kid/{k4}")
s, _, h = ck.get(f"/Charity/Kid/{k4}"); n_before = h.split('id="kiswa-history"')[0].split('id="child-info"')[0].count("<tr>") - 1
nxt4 = re.search(r'name="driveId"[^>]*>\s*<option value="(\d+)"', h).group(1)
s, u, h = ck.post(f"/Charity/Kid/{k4}?handler=Drive", {"driveId": nxt4, "copy": "true"}, page=f"/Charity/Kid/{k4}")
n_after = h.split('id="kiswa-history"')[0].split('id="child-info"')[0].count("<tr>") - 1
check(f"copy keeps two pieces of a kind ({n_before} → {n_after})", n_before == 5 and n_after == 5 and h.split('id="kiswa-history"')[0].count("EU 25") == 2)
# Guessing: a few typos don't lock, too many do, even sent at once, and the right password waits too.
for i in range(3): Client().login("C1", f"typo{i}")
s, u, _ = Client().login("C1", "kiswa2026"); check("a few typos don't lock the account", "/Charity" in u)
import concurrent.futures
with concurrent.futures.ThreadPoolExecutor(20) as ex: list(ex.map(lambda i: Client().login("S5", f"guess{i}"), range(20)))
s, u, h = Client().login("S5", "spaced123 ")
check("many guesses at once lock the account", "/Store" not in u and 'id="account-locked"' in h)

# ---------- Search engines ----------
se = Client()
s, _, h = se.get("/robots.txt"); check("robots.txt points to the sitemap", s == 200 and f"Sitemap: {B}/sitemap.xml" in h)
s, _, h = se.get("/sitemap.xml")
check("sitemap lists the public pages in both languages", s == 200 and all(f"<loc>{B}{p}</loc>" in h and f"<loc>{B}{p}?lang=en</loc>" in h for p in ["/", "/Children", "/Stores"]))
check("sitemap leaves out private pages", not re.search(r"/(Charity|Store|Admin|Child|p)/|/Login|/Password", h))
s, _, h = se.get("/Children?campaign=Winter")
check("a public page has one canonical address, without filters", h.count('rel="canonical"') == 1 and f'<link rel="canonical" href="{B}/Children" />' in h)
check("a public page links its other language", f'<link rel="alternate" hreflang="en" href="{B}/Children?lang=en" />' in h and 'hreflang="x-default"' in h)
check("a public page has a description and sharing tags", '<meta name="description"' in h and 'property="og:image"' in h and 'name="twitter:card"' in h)
s, _, h = se.get("/Children?lang=en"); check("the English page's own address is ?lang=en", f'<link rel="canonical" href="{B}/Children?lang=en" />' in h)
s, _, h = se.get("/?lang=ar"); check("home has its structured data", '"@type":"Organization"' in h and '"@type":"WebSite"' in h)
check("home title says what Kiswa does", re.search(r"<title>[^<]*اكسُ", h) is not None)
check("the language switch links the page's English address", 'href="/?lang=en" hreflang="en"' in h)
s, _, h = se.get("/Login"); check("the sign-in page is kept out of search", '<meta name="robots" content="noindex, nofollow" />' in h)
s, _, h = se.get("/Child/K-0004")
check("a child's page is kept out of search but can be shared", '<meta name="robots" content="noindex" />' in h and 'property="og:description"' in h and 'rel="canonical"' not in h)
s, _, _ = se.get("/Child/K-9999"); check("an unknown child is a real 404", s == 404)
s, _, _ = se.get("/p/no-such-pledge"); check("an unknown pledge link is a real 404", s == 404)
s, _, _ = se.get("/no-such-page"); check("an unknown address is a real 404", s == 404)
s, _, h = ck.get("/Charity/Index"); check("dashboards are kept out of search", '<meta name="robots" content="noindex, nofollow" />' in h)

if DB:
    import sqlite3
    db = sqlite3.connect(DB)
    def expire(code): db.execute("UPDATE Pledges SET ExpiresAt = '2020-01-01 00:00:00' WHERE Code = ?", (code,)); db.commit()
    # A money pledge whose hold ran out: its pieces go to another donor, and the charity can't take money for it.
    dm = Client(); s, _, h = dm.get("/Child/K-0002"); k2open = items_of(h)
    s, u, h = dm.post("/Child/K-0002", {"Scope": "some", "ItemIds": k2open[:1], "Method": "Money", "DonorName": "m", "DonorPhone": "3135550020"})
    mcode = pledge_code(h); expire(mcode)
    s, u, h = Client().post("/Child/K-0002", {"Scope": "some", "ItemIds": k2open[:1], "Method": "Self", "DonorName": "n", "DonorPhone": "3135550021"})
    check("a run-out hold's piece goes to the next donor", "/p/" in u)
    mid = db.execute("SELECT Id FROM Pledges WHERE Code = ?", (mcode,)).fetchone()[0]
    s, _, h = ck.get(f"/Charity/Pledge/{mid}"); check("no money button for a pledge holding nothing", 'id="money-nothing-held"' in h and "handler=Money" not in h)
    s, _, h = ck.post(f"/Charity/Pledge/{mid}?handler=Money", {}, page=f"/Charity/Pledge/{mid}")
    check("charity can't record money for it", db.execute("SELECT MoneyReceivedAt FROM Pledges WHERE Id = ?", (mid,)).fetchone()[0] is None)
    # A piece that failed the check and was never exchanged goes back to donors once its fresh hold runs out.
    s, _, h = ck.get("/Charity/Pledges"); rp = re.search(r'/Charity/Pledge/(\d+)', h)
    rj = db.execute("SELECT i.Id, p.Code, p.ExpiresAt FROM Items i JOIN Pledges p ON p.Id = i.PledgeId WHERE i.Status = 5 AND p.Method != 0").fetchone()
    expire(rj[1]); Client().get("/Children")
    check("a rejected piece nobody exchanged goes back to donors", db.execute("SELECT Status FROM Items WHERE Id = ?", (rj[0],)).fetchone()[0] == 0)
else:
    print("SKIP hold run-out checks (pass the database file as a second argument)")
m = next((re.search(r"icon_names=([a-z0-9_,]+)", h) for h in seen if "icon_names=" in h), None)
listed = set(m.group(1).split(",")) if m else set()
shown = {i for h in seen for i in re.findall(r'class="ms(?: [^"]*)?"[^>]*>\s*([a-z0-9_]+)\s*<', h)}
check("every icon on the pages is in the icon font", bool(listed) and not shown - listed)
if shown - listed: print("   missing icons:", ", ".join(sorted(shown - listed)))
print("FAILS", fails)
