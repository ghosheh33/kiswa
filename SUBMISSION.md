# BuildGood submission draft: Kiswa (كسوة)

## Project name
Kiswa (كسوة), "a new set of clothes", the outfit given to a child for Eid or a new season.

## One-line pitch
Kiswa turns orphan clothing drives into an organised, checked process: charities list each child's sizes by code, donors take on a full outfit or one piece, and a piece only counts once the charity confirms it arrived new, in the right size and with an invoice.

## The problem
Before every Eid, winter and new school year, orphan charities run clothing drives with paper lists, phone calls and WhatsApp groups. Donors who want to help don't know what each child still needs or in which size. Some children receive two jackets while others get nothing, pieces arrive in the wrong size or used, and staff spend days matching bags to children. Donors rarely learn whether what they gave reached a child, and children's privacy is at risk when names and photos are shared to raise support.

## Our solution
1. **Children listed by code only.** The charity registers each child as a code such as K-0009, with gender, age range, height and weight, campaign (Eid, winter, back to school, each with dates that never overlap), sizes and the pieces needed. No name, photo or personal data.
2. **Full or partial sponsorship.** A donor takes on the whole outfit or one piece or more. The other pieces stay open for other donors.
3. **Three ways to give.** Give the money to the charity, buy from a partner store that delivers to the charity, or buy the pieces and deliver them yourself.
4. **No duplicates.** Chosen pieces are held for that donor for 7 days, and two donors can never take the same piece.
5. **Checked on arrival.** A partner store's order arrives new, in size and with its invoice, so the charity confirms receipt or reports a problem with a reason. Pieces a donor buys themselves are checked: new, matching size, invoice attached. A piece that fails gets a reason the donor sees, so it can be exchanged.
6. **"Fully clothed".** When every piece has passed, the child is marked complete, and each donor's tracking page shows it.

## What we built during build week
A working web app (ASP.NET Core 8, EF Core with SQLite, QRCoder, Bootstrap) with a full Arabic (right to left) and English interface:

- "Clothe a child" list with filters for campaign, gender, age and charity, sorted so the least-clothed children come first, with a progress bar for each child.
- Child page with full or partial sponsorship, three ways to give, and a check that the chosen store sells each piece.
- Pledge code and QR (KS-XXXXX) with a private tracking page showing each piece's status and any rejection reason. Donors who buy themselves upload their invoice there, and can cancel to release pieces.
- Charity dashboard: counts, pieces waiting to be checked, money to collect, pieces to exchange, and a search by pledge code at the door.
- Charity tools: dated campaigns, register children with height, weight and a size for every piece (including an "Other" piece they name), copy a child to the next campaign one size up, confirm money received, confirm store deliveries, check donor-bought pieces, a campaign report that prints or exports to Excel, and WhatsApp reminders to donors whose hold is ending.
- Store dashboard: orders with sizes, donor contact and delivery charity, marked sent with an invoice photo or PDF and total.
- Inventory pages between each store and charity: pieces ordered, sent, received and with a problem, with values and invoice totals.
- Platform admin: adds charities and stores, edits, stops or restarts accounts, and resets passwords.
- Multiple charities and stores, each seeing only their own children and orders.
- Demo data so judges can try every path in a few minutes, shown in English when the interface is in English.
- 185 automated end-to-end checks in both languages.

## How judges sign in
Open the live link: https://kiswa-o30y.onrender.com (the free server sleeps when idle, so the first visit can take about a minute). Donor pages need no account. To see the charity and store sides, press **Sign in** and use code **C1** (a charity) or **S3** (a partner store), password **kiswa2026**. These are demo accounts with demo data only.

## Tools we used
ASP.NET Core 8 (Razor Pages), Entity Framework Core with SQLite, QRCoder and Bootstrap, hosted on Render (free web service, Docker). Fonts from Google Fonts (Readex Pro, IBM Plex Sans Arabic, Plus Jakarta Sans, Inter) and Material Symbols icons. The look takes ideas from Magic UI, Aceternity UI, React Bits and HeroUI (scroll fade-in, counting numbers, spotlight cards, a moving strip and a dot background), rewritten in plain CSS and a small script, with no React. Built with help from Claude, an AI assistant, for code, tests and writing.

## Privacy and trust
- No child names, photos or personal data anywhere; a private note stays inside the charity.
- Donor name and phone are seen only by the charity and the chosen store.
- Invoices are stored outside the public web folder, checked by file type and content, capped at 5 MB, and open only to the charity and store on that pledge.
- Charity and store accounts only see their own data. Passwords are stored as salted hashes, and failed sign-ins are slowed down.

## Demo (3 minutes)
1. Press **English** in the top bar. Open **Clothe a child** and pick a child. Take on two pieces and choose "Buy from a partner store", picking The Kids' House.
2. Try the same pieces in a second browser window: they are already held, so nobody can duplicate them.
3. Sign in as store **S3** (password `kiswa2026`). Open the order, attach any PNG or PDF as the invoice with a total, and mark it sent.
4. Sign in as the child's charity (**C1** or **C2**). Open the pledge and press **Received** on one piece, and open **Something wrong with it?** on the other to report it with a reason. Back on the donor's tracking page, the reason shows.
5. Receive the exchanged piece. When every piece is in, the child shows **Fully clothed** on the donor's page and in the charity's campaign report.

## Social impact
- Every child gets the right size, new, for the season, without duplicates or gaps.
- Charity staff save the days spent matching bags and lists, and keep invoices and checks on record.
- Donors give with confidence and see the result, which encourages giving again.
- Local stores get steady orders from the community.

## Sustainability and next steps
Next steps: a pilot with partner charities for the next campaign, SMS updates to donors, and online payment straight to the charity's own account.

## Success metrics
Children fully clothed per campaign, average days to complete an outfit, share of pieces that pass inspection first time, share of donors who give again, and number of partner charities and stores.

---

## ملخص بالعربية
**كسوة** منصة لتنظيم كسوة الأيتام. تسجّل الجمعية كل طفل برمز فقط مع مقاساته والقطع التي يحتاجها، ويختار المتبرع التكفل بالكسوة كاملة أو بقطعة أو أكثر، عبر دفع المبلغ للجمعية أو الشراء من متجر شريك أو الشراء والتسليم بنفسه. تُحجز القطع للمتبرع سبعة أيام حتى لا تتكرر، وتفحص الجمعية كل قطعة عند الاستلام (جديدة، بالمقاس المطلوب، ومعها فاتورة). وعندما تُقبل كل القطع يظهر الطفل "اكتملت الكسوة". التطبيق يعمل بالعربية والإنجليزية، ويحفظ خصوصية الأطفال والمتبرعين، ويعطي الجمعية تقارير للحملات وجرداً مع المتاجر.
