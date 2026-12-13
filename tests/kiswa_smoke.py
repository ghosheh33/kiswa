import re, sys, uuid, http.cookiejar, urllib.request, urllib.parse, urllib.error
B = sys.argv[1]
fails = 0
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
            r = self.op.open(B + p); return r.status, r.geturl(), r.read().decode(errors="replace")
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
            r = self.op.open(req); return r.status, r.geturl(), r.read().decode(errors="replace")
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
s, u, h = d1.post("/Child/K-0006", {"Scope": "some", "ItemIds": [ids[0]], "Method": "Self", "DonorName": "متبرع اختبار", "DonorPhone": "0790000001"})
self_url = urllib.parse.urlparse(u).path; self_code = pledge_code(h)
check("self pledge created and tracked", "/p/" in u and self_code is not None)
check("donor page shows the warm reminder", "reminder-card" in h and "نتظر" in h and "ذكّرني في تقويمي" in h)
s, _, h = d1.get(self_url + "/reminder"); r = __import__("json").loads(h)
check("reminder JSON is due and gentle", r["due"] and "نتظر" in r["body"] and "فرحت" in r["body"] and r["url"] == self_url)
s, _, h = d1.get(self_url + "/reminder.ics")
check("calendar reminder has alarms", "BEGIN:VCALENDAR" in h and h.count("BEGIN:VALARM") == 2 and self_url in h)
s, _, h = d1.get("/p/unknown-token/reminder"); check("unknown pledge has no reminder", s == 404)
s, u, h = d2.post("/Child/K-0006", {"Scope": "some", "ItemIds": [ids[0]], "Method": "Self", "DonorName": "متبرع ثان", "DonorPhone": "0790000002"})
check("no duplicate: same piece can't be reserved twice", "/p/" not in u)
s, u, h = d2.post("/Child/K-0006", {"Scope": "all", "Method": "Store", "StoreId": s2, "DonorName": "متبرع ثان", "DonorPhone": "0790000002"})
check("store that doesn't sell the type is refused", "/p/" not in u)
s, u, h = d2.post("/Child/K-0006", {"Scope": "all", "Method": "Store", "StoreId": s3, "DonorName": "متبرع ثان", "DonorPhone": "0790000002"})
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
check("store sees its order with donor phone", store_code in h and "0790000002" in h)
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
s, u, h = d1.post("/Child/K-0007", {"Scope": "some", "ItemIds": k7[:1], "Method": "Self", "DonorName": "Test", "DonorPhone": "0790000003"})
cu = urllib.parse.urlparse(u).path
s, _, h = d1.post(cu + "?handler=Cancel", {}, page=cu); check("cancel releases the piece", "عادت متاحة" in h)
s, _, h = d1.get("/Child/K-0007"); check("released piece open again", k7[0] in items_of(h))

# ---------- charity registers a child ----------
ck = Client(); ck.login("C1")
s, _, h = ck.post("/Charity/Kids?handler=Add", {"gender": "Girl", "age": "", "campaign": "Winter"}, page="/Charity/Kids")
check("register needs age and pieces", "اختر الفئة العمرية" in h)
reg = {"gender": "Girl", "age": "8-10", "campaign": "Winter", "note": "File 77"}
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
    s, _, h = e.get(p); left = [x for x in arabic_left(h) if "قبعة" not in x and "حقيبة" not in x]  # piece names typed in Arabic are data
    check(f"no Arabic left on {p}", not left)
    if left: print("   ", left[:5])
s, _, h = e.post("/Child/K-0007", {"Scope": "some", "ItemIds": k7[:1], "Method": "Self", "DonorName": "", "DonorPhone": ""})
check("English validation", "name" in h.lower() and not arabic_left(h))
e.login("C1")
for p in ["/Charity/Index", "/Charity/Kids", "/Charity/Pledges", f"/Charity/Pledge/{mp}", "/Charity/Inventory", f"/Charity/Kid/{kid}"]:
    s, _, h = e.get(p); left = [x for x in arabic_left(h) if "قبعة" not in x and "حقيبة" not in x]  # piece names typed in Arabic are data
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
check("short password refused", "C3" not in h and "8" in h)
s, u, h = ad.post("/Admin/Charities", {"Name": "جمعية تجربة", "NameEn": "Test Society", "Area": "عمّان", "Password": "newpass123"})
check("admin adds charity C3", "added=C3" in u and "جمعية تجربة" in h)
nc = Client(); s, u, h = nc.login("C3", "newpass123"); check("new charity can sign in", "/Charity" in u)
s, _, h = Client().get("/Stores"); check("stores show general categories, no sent count", "ستاتي" in h and "ولادي" in h and "طلبات أرسلها" not in h)
s, u, h = ad.post("/Admin/Stores", {"Name": "متجر تجربة", "Area": "إربد", "Password": "newpass123", "Sells": ["shirt"]})
check("store needs a real category", "added=" not in u)
s, u, h = ad.post("/Admin/Stores", {"Name": "متجر تجربة", "Area": "إربد", "Password": "newpass123", "Sells": ["men", "women"]})
check("admin adds store S4", "added=S4" in u and "متجر تجربة" in h)
ns = Client(); s, u, h = ns.login("S4", "newpass123"); check("new store can sign in", "/Store" in u)
s, _, h = Client().get("/Stores"); check("new store shows to donors", "متجر تجربة" in h)
s, u, h = c.post("/Admin/Charities", {"Name": "x", "Area": "y", "Password": "newpass123"}, page="/Charity/Index")
check("charity can't add charities", "added=" not in u)
print("FAILS", fails)
