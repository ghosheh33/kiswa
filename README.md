# Kiswa (كسوة)

A web app that organises clothing for orphans. Charities list each child's needs by code only, donors take on the whole outfit or single pieces, and a piece only counts once the charity has checked it.

Built with ASP.NET Core 8 (Razor Pages), EF Core with SQLite, QRCoder and Bootstrap. The interface is Arabic (right to left) and English, with a switch on every page.

## Run it

You need the .NET 8 SDK.

```
dotnet run --environment Development
```

Then open http://localhost:5021. The database `kiswa.db` and demo data are created on first run. Delete `kiswa.db` to start again.

The database is kept up to date with EF Core migrations (`Data/Migrations`), so updating the app keeps its data. A database made by an older Kiswa, before migrations, can't be upgraded: on start it is kept aside as `kiswa.db.before-migrations-<time>` (never deleted) and a new one is created. After changing the data model, add a migration:

```
dotnet tool install --global dotnet-ef --version 8.0.11
dotnet ef migrations add <Name> --output-dir Data/Migrations
```

## Live demo

https://kiswa-o30y.onrender.com (free Render server: the first visit after a quiet spell can take about a minute).

## Run it on Render

Create a free Web Service from this public repository. Render finds the `Dockerfile` and builds it; no settings are needed.

## Run it on Replit

1. In Replit, choose **Import from GitHub** and pick this repository (or upload the files).
2. Press **Run**. Replit installs .NET 8 from `replit.nix` and starts the app in demo mode.
3. To get a public link, press **Deploy** and choose an Autoscale deployment. The build and run commands are already in `.replit`.

The deployed app recreates its demo data on each start, with the demo password `kiswa2026`.

## Search engines

Once the site has its real address, set `PublicBaseUrl` to it (for example `https://kiswa.example.org`, as an environment variable `PublicBaseUrl` or in `appsettings.json`). Canonical links, `sitemap.xml`, `robots.txt`, `llms.txt` and sharing previews use it; until it is set they use the address of each request.

- Indexed: the home page, the children list and the partner stores, in Arabic (`/Children`) and English (`/Children?lang=en`).
- Kept out of search: each child's page (it can still be shared), pledge links, sign-in and the dashboards.
- Icons: the browser loads only the icons listed in `Services/IconFont.cs`. Add a new icon there, or it shows as its name.

After going live, add the site to Google Search Console and Bing Webmaster Tools and submit `/sitemap.xml`.

## Demo accounts (Development only)

Sign in at `/Login` with password `kiswa2026`:

| Code | Account |
|------|---------|
| C1 | Hope Orphan Care Society (Dearborn, MI) |
| C2 | Smile Orphans Society (Paterson, NJ) |
| S1 | Elegance Kids Wear (Dearborn, MI), sells clothes |
| S2 | First Step Shoes (Brooklyn, NY), sells shoes and socks |
| S3 | The Kids' House (Paterson, NJ), sells everything |
| ADMIN | Platform admin: overview of every charity, store and pledge; adds charities and stores, edits them, stops or restarts an account, and sets a new password when one is forgotten |

Outside Development the demo password comes from the `DemoPassword` setting, and the admin password from `AdminPassword` (it falls back to `DemoPassword`). Change it before any real use. Charities and stores change their own password from the Password page in their control panel; that signs out their other sessions. A stopped account can't sign in, its open sessions end, and donors don't see it.

## How it works

1. **Campaigns**: each charity sets its campaigns (Eid, winter, back to school) with a first and last day. A charity's campaigns can never overlap, and each campaign has its own clothing for a child. Donors see a child only while its campaign is open.
2. **Charity** registers a child as a code (K-0009) in a campaign, with gender, age range, height, weight, notes for donors (never a name), and the pieces needed, each with its own size. Tops and trousers get a suggested size from the height, which the charity can change. A piece not on the list can be added as **Other** with its own name. A private note stays inside the charity. When the next campaign comes, the charity starts the child's clothing for it, optionally copying the pieces one size up; the earlier campaign's pieces stay as history. The children list can be searched by code or note and filtered by campaign and progress.
3. **Donor** opens "Clothe a child", picks a child, and takes on the full outfit or some pieces. They choose one of three ways: give the money to the charity, buy from a partner store, or buy and deliver it themselves.
4. The chosen pieces are **held for 7 days** for that donor so nobody duplicates them, and never past the campaign's last day, so the donor delivers in time. Each piece is reserved in one database statement, so two donors can never take the same piece.
5. The donor gets a **pledge code and QR** (KS-XXXXX) and a private tracking page with the delivery deadline and the charity's phone number (call or WhatsApp). The charity can call or WhatsApp the donor from the pledge page. Its dashboard shows the days left in the campaign and the donors whose deadline is within 3 days, with a ready WhatsApp reminder. Store pledges show the store's phone too.
6. **Stores** list general categories (men's, women's, boys', girls', shoes), plus **Other** with anything else in their own words (school bags, stationery...). The admin sets this when adding a store, and the store can change it from its own page. A store can take a piece when it sells for that child: boys' or men's for a boy, girls' or women's for a girl, shoes for shoes, and an Other piece from a store that sells other goods. The store sees its orders with sizes, the donor's contact and where to deliver, then marks the order sent with its invoice.
7. **Charity** confirms a store order arrived (it comes new, in the size ordered and with the store's invoice), or reports a problem with a piece. For money and self pledges it confirms money received when needed, then checks each piece: new, right size, invoice attached. A piece that fails gets a reason the donor can see, and can be exchanged and checked again.
8. **Campaign report**: per campaign, children clothed, pieces received, on their way and missing, and the donors still to follow up. Printable, and downloadable as a CSV file that Excel opens in Arabic.
9. **Inventory**: the store and the charity each have an inventory page listing every piece ordered between them (ordered, sent, accepted, not accepted), with estimated values and invoice totals, filterable and printable. Both sides see the same numbers.
10. When every piece is accepted, the child shows as **Fully clothed**. The home page counts completed children, checked pieces, pieces still needed and pledges.

## Privacy

- No names, photos or personal data of children anywhere in the app.
- Donor name and phone are seen only by the charity and the chosen store.
- Invoices are stored outside the web root, checked by type and content, capped at 5 MB, and open only for the charity and the store on that pledge.
- Passwords stored as salted PBKDF2 hashes; failed sign-ins are slowed down, and after 5 wrong tries an account code is locked for 15 minutes.

## Tests

`tests/kiswa_smoke.py` runs 185 end-to-end checks (start the app on a fresh database, then `python3 tests/kiswa_smoke.py http://127.0.0.1:5021 kiswa.db`; the database file is optional and lets the last checks make a hold run out) in Arabic and English: reservation and no duplicates, all three ways to give, store sending with invoice, inspection accept and reject, completion, access between charities and stores, invoice validation, campaigns (no overlap, holds end with the campaign), child details, store Other goods, phone contact, account management and passwords, the campaign report, search, suggested sizes, and the language switch.
