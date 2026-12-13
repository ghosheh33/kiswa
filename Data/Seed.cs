namespace Kiswa.Data;

/// <summary>Demo data so the app tells its story on first run. Demo accounts are listed in README.</summary>
public static class Seed
{
    /// <summary>English for the demo data only, so judges can follow the demo in English.</summary>
    public static readonly Dictionary<string, string> English = new()
    {
        ["ديربورن، ميشيغان"] = "Dearborn, MI", ["باترسون، نيوجيرسي"] = "Paterson, NJ", ["بروكلين، نيويورك"] = "Brooklyn, NY",
        ["لون غامق"] = "Dark color", ["كم طويل"] = "Long sleeves", ["حذاء رياضي"] = "Sports shoes",
        ["مقاس الخصر 32"] = "Waist 32", ["المقاس أصغر من المطلوب"] = "Smaller than the size asked for",
        ["فاعل خير"] = "An anonymous donor", ["عائلة جونسون"] = "The Johnson family", ["إميلي"] = "Emily",
        ["مجموعة صديقات"] = "A group of friends", ["متبرع تجريبي"] = "Demo donor",
        ["الوصي والهاتف في ملف الجمعية"] = "Guardian and phone are in the charity's file",
        ["يحب اللون الأزرق"] = "Likes blue", ["قدمها عريضة قليلاً"] = "Slightly wide feet", ["طويل بالنسبة لعمره"] = "Tall for his age",
    };

    public static void Run(AppDb db, string demoPassword)
    {
        if (db.Charities.Any()) return;
        var hash = Security.HashPin(demoPassword);

        var amal = new Charity { Code = "C1", Name = "جمعية الأمل لرعاية الأيتام", NameEn = "Hope Orphan Care Society", Area = "ديربورن، ميشيغان", Phone = "313-555-0101", PasswordHash = hash };
        var basma = new Charity { Code = "C2", Name = "جمعية بسمة للأيتام", NameEn = "Smile Orphans Society", Area = "باترسون، نيوجيرسي", Phone = "973-555-0102", PasswordHash = hash };
        db.Charities.AddRange(amal, basma);
        db.SaveChanges();

        // Campaigns around today, so the demo always has an open one. A charity's campaigns never overlap.
        var today = Labels.Today();
        var amalEid = new Drive { CharityId = amal.Id, Kind = Campaign.Eid, StartsOn = today.AddDays(-150), EndsOn = today.AddDays(-120) };
        var amalNow = new Drive { CharityId = amal.Id, Kind = Campaign.Winter, StartsOn = today.AddDays(-20), EndsOn = today.AddDays(40) };
        var amalNext = new Drive { CharityId = amal.Id, Kind = Campaign.Eid, StartsOn = today.AddDays(60), EndsOn = today.AddDays(90) };
        var basmaNow = new Drive { CharityId = basma.Id, Kind = Campaign.School, StartsOn = today.AddDays(-15), EndsOn = today.AddDays(30) };
        db.Drives.AddRange(amalEid, amalNow, amalNext, basmaNow);

        var anaqa = new Store { Code = "S1", Name = "متجر الأناقة لملابس الأطفال", NameEn = "Elegance Kids Wear", Area = "ديربورن، ميشيغان",
            Sells = "boys,girls", Phone = "313-555-0201", PasswordHash = hash };
        var khutwa = new Store { Code = "S2", Name = "أحذية الخطوة", NameEn = "First Step Shoes", Area = "بروكلين، نيويورك", Sells = "shoes", Phone = "718-555-0202", PasswordHash = hash };
        var beit = new Store { Code = "S3", Name = "بيت الطفل", NameEn = "The Kids' House", Area = "باترسون، نيوجيرسي",
            Sells = "men,women,boys,girls,shoes", Phone = "973-555-0203", PasswordHash = hash };
        db.Stores.AddRange(anaqa, khutwa, beit);
        db.SaveChanges();

        var n = 0;
        Child Kid(Charity c, Gender g, string age, Drive camp, string shirt, string pants, string shoe, params (string Type, string? Notes)[] items)
        {
            n++;
            var child = new Child
            {
                CharityId = c.Id, Code = $"K-{n:D4}", Gender = g, AgeBand = age, DriveId = camp.Id, Campaign = camp.Kind,
                CreatedAt = DateTime.UtcNow.AddDays(-12),
                PrivateNote = "الوصي والهاتف في ملف الجمعية"
            };
            foreach (var (type, notes) in items)
            {
                var t = Labels.Type(type)!;
                var size = t.SizeFrom switch { "pants" => pants, "shoe" => shoe, _ => shirt };
                child.Items.Add(new NeedItem { DriveId = camp.Id, Type = type, Size = size, Notes = notes, Price = t.Price });
            }
            db.Children.Add(child);
            return child;
        }

        var k1 = Kid(amal, Gender.Boy, "8-10", amalNow, "10Y", "10Y", "EU 33", ("shirt", null), ("trousers", "لون غامق"), ("shoes", null), ("socks", null));
        var k2 = Kid(amal, Gender.Girl, "5-7", amalNow, "6Y", "6Y", "EU 28", ("dress", "كم طويل"), ("shoes", null), ("socks", null), ("underwear", null));
        var k3 = Kid(amal, Gender.Boy, "11-13", amalNow, "12Y", "12Y", "EU 36", ("jacket", null), ("sweater", null), ("trousers", null), ("shoes", null));
        Kid(amal, Gender.Girl, "2-4", amalNow, "3Y", "3Y", "EU 24", ("jacket", null), ("sweater", null), ("pyjamas", null), ("socks", null));
        var k5 = Kid(basma, Gender.Boy, "14-17", basmaNow, "16Y", "مقاس الخصر 32", "EU 41", ("uniform", null), ("shoes", "حذاء رياضي"), ("socks", null));
        Kid(basma, Gender.Girl, "8-10", basmaNow, "9Y", "9Y", "EU 31", ("uniform", null), ("shoes", null), ("shirt", null));
        Kid(basma, Gender.Boy, "5-7", basmaNow, "6Y", "6Y", "EU 29", ("shirt", null), ("trousers", null), ("shoes", null));
        Kid(amal, Gender.Girl, "11-13", amalNow, "12Y", "12Y", "EU 35", ("dress", null), ("shoes", null));
        (k1.HeightCm, k1.WeightKg, k1.PublicNote) = (138, 31, "يحب اللون الأزرق");
        (k2.HeightCm, k2.WeightKg, k2.PublicNote) = (116, 20.5, "قدمها عريضة قليلاً");
        (k3.HeightCm, k3.WeightKg, k3.PublicNote) = (156, 42, "طويل بالنسبة لعمره");
        // K-0001 was also clothed in the last Eid campaign: that clothing stays as history.
        foreach (var (type, size) in new[] { ("shirt", "9Y"), ("trousers", "9Y"), ("shoes", "EU 32") })
            k1.Items.Add(new NeedItem { DriveId = amalEid.Id, Type = type, Size = size, Price = Labels.Type(type)!.Price, Status = ItemStatus.Accepted, AcceptedAt = DateTime.UtcNow.AddDays(-125) });
        db.SaveChanges();

        Pledge P(Child c, Method m, string donor, bool full, int daysAgo, Store? store = null) => new()
        {
            Code = Security.NewPledgeCode(), Token = Security.NewToken(), ChildId = c.Id, Method = m, FullSponsorship = full,
            DonorName = donor, DonorPhone = "555-XXX-XXXX", StoreId = store?.Id,
            CreatedAt = DateTime.UtcNow.AddDays(-daysAgo), ExpiresAt = DateTime.UtcNow.AddDays(-daysAgo) + Kiswa.Services.Pledges.HoldFor
        };
        void Link(Pledge p, IEnumerable<NeedItem> items, ItemStatus st)
        {
            foreach (var i in items) { i.Pledge = p; i.Status = st; if (st == ItemStatus.Accepted) i.AcceptedAt = DateTime.UtcNow.AddDays(-2); }
        }
        void Passed(Pledge p, IEnumerable<NeedItem> items)
        {
            foreach (var i in items) db.Inspections.Add(new Inspection { NeedItem = i, PledgeId = p.Id, IsNew = true, SizeMatches = true, HasInvoice = true, Accepted = true, At = DateTime.UtcNow.AddDays(-2) });
        }

        // K-0001: fully sponsored with money, bought by the charity and checked: complete.
        var p1 = P(k1, Method.Money, "عائلة جونسون", true, 9);
        p1.MoneyReceivedAt = DateTime.UtcNow.AddDays(-8);
        // K-0002: dress bought by the donor, shoes on their way from a partner store.
        var p2 = P(k2, Method.Self, "إميلي", false, 6);
        var p3 = P(k2, Method.Store, "فاعل خير", false, 2, khutwa);
        p3.StoreSentAt = DateTime.UtcNow.AddHours(-20); p3.InvoiceBy = "store"; p3.InvoiceTotal = 24.5m; p3.InvoiceAt = p3.StoreSentAt;
        // K-0003: a donor took two pieces; the sweater was the wrong size.
        var p4 = P(k3, Method.Self, "مجموعة صديقات", false, 3);
        // K-0005: money promised, not received yet.
        var p5 = P(k5, Method.Money, "فاعل خير", false, 1);
        db.Pledges.AddRange(p1, p2, p3, p4, p5);
        db.SaveChanges();

        Link(p1, k1.Current, ItemStatus.Accepted); Passed(p1, k1.Current);
        var dress = k2.Items.Single(i => i.Type == "dress"); Link(p2, new[] { dress }, ItemStatus.Accepted); Passed(p2, new[] { dress });
        Link(p3, k2.Items.Where(i => i.Type == "shoes"), ItemStatus.Sent);
        Link(p4, k3.Items.Where(i => i.Type == "jacket"), ItemStatus.Reserved);
        var sweater = k3.Items.Single(i => i.Type == "sweater");
        Link(p4, new[] { sweater }, ItemStatus.Rejected);
        sweater.RejectReason = "المقاس أصغر من المطلوب";
        db.Inspections.Add(new Inspection { NeedItem = sweater, PledgeId = p4.Id, IsNew = true, SizeMatches = false, HasInvoice = true, Accepted = false, Reason = sweater.RejectReason });
        Link(p5, k5.Items.Where(i => i.Type is "uniform" or "shoes"), ItemStatus.Reserved);
        db.SaveChanges();
    }
}
