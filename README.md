# Kiswa (كسوة)

A web app that organises clothing for orphans. Charities list each child's needs by code only, donors take on the whole outfit or single pieces, and a piece only counts once the charity has checked it.

Built with ASP.NET Core 8 (Razor Pages), EF Core with SQLite, QRCoder and Bootstrap. The interface is Arabic (right to left) and English, with a switch on every page.

## Run it

You need the .NET 8 SDK.

```
dotnet run --environment Development
```

Then open http://localhost:5021. The database `kiswa.db` and demo data are created on first run. Delete `kiswa.db` to start again.

## Live demo

https://kiswa-o30y.onrender.com (free Render server: the first visit after a quiet spell can take about a minute).

## Run it on Render

Create a free Web Service from this public repository. Render finds the `Dockerfile` and builds it; no settings are needed.

## Run it on Replit

1. In Replit, choose **Import from GitHub** and pick this repository (or upload the files).
2. Press **Run**. Replit installs .NET 8 from `replit.nix` and starts the app in demo mode.
3. To get a public link, press **Deploy** and choose an Autoscale deployment. The build and run commands are already in `.replit`.

The deployed app recreates its demo data on each start, with the demo password `kiswa2026`.

## Demo accounts (Development only)

Sign in at `/Login` with password `kiswa2026`:

| Code | Account |
|------|---------|
| C1 | Al-Amal Orphan Care Society (Marka) |
| C2 | Basma Orphans Society (Zarqa) |
| S1 | Al-Anaqa Kids Wear (Marka), sells clothes |
| S2 | Al-Khutwa Shoes (Tabarbour), sells shoes and socks |
| S3 | Beit Al-Tifl (Zarqa), sells everything |
| ADMIN | Platform admin: overview of every charity, store and pledge, and adds new charities and stores |

Outside Development the demo password comes from the `DemoPassword` setting, and the admin password from `AdminPassword` (it falls back to `DemoPassword`). Change it before any real use.

## How it works

1. **Charity** registers a child as a code (K-0009) with gender, age range, campaign (Eid, winter, back to school), and the pieces needed, each with its own size. A piece not on the list can be added as **Other** with its own name. A private note stays inside the charity.
2. **Donor** opens "Clothe a child", picks a child, and takes on the full outfit or some pieces. They choose one of three ways: give the money to the charity, buy from a partner store, or buy and deliver it themselves.
3. The chosen pieces are **held for 7 days** for that donor so nobody duplicates them. Each piece is reserved in one database statement, so two donors can never take the same piece.
4. The donor gets a **pledge code and QR** (KS-XXXXX) and a private tracking page.
5. **Stores** list general categories (men's, women's, boys', girls', shoes). A store can take a piece when it sells for that child: boys' or men's for a boy, girls' or women's for a girl, and shoes for shoes. The store sees its orders with sizes, the donor's contact and where to deliver, then marks the order sent with its invoice.
6. **Charity** confirms a store order arrived (it comes new, in the size ordered and with the store's invoice), or reports a problem with a piece. For money and self pledges it confirms money received when needed, then checks each piece: new, right size, invoice attached. A piece that fails gets a reason the donor can see, and can be exchanged and checked again.
7. **Inventory**: the store and the charity each have an inventory page listing every piece ordered between them (ordered, sent, accepted, not accepted), with estimated values and invoice totals, filterable and printable. Both sides see the same numbers.
8. When every piece is accepted, the child shows as **Fully clothed**. The home page counts completed children, checked pieces, pieces still needed and pledges.

## Privacy

- No names, photos or personal data of children anywhere in the app.
- Donor name and phone are seen only by the charity and the chosen store.
- Invoices are stored outside the web root, checked by type and content, capped at 5 MB, and open only for the charity and the store on that pledge.
- Passwords stored as salted PBKDF2 hashes; failed sign-ins are slowed down.

## Tests

`tests/kiswa_smoke.py` runs 62 end-to-end checks (start the app on a fresh database, then `python3 tests/kiswa_smoke.py http://127.0.0.1:5021`) in Arabic and English: reservation and no duplicates, all three ways to give, store sending with invoice, inspection accept and reject, completion, access between charities and stores, invoice validation, and the language switch.
