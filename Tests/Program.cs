using System.Text.Json;
LevelTests.Check();if(args.Contains("--levels"))return;
await RaidShotTests.Run(); if(args.Contains("--shots"))return;
await UpdateTests.Verify();
if(args[0]=="--download"){
    using var client=new HttpClient();
    client.DefaultRequestHeaders.UserAgent.ParseAdd("TarkovPlus-test");
    var json=await client.GetByteArrayAsync($"https://api.github.com/repos/{Release.Repo}/releases/latest");
    using var doc=JsonDocument.Parse(json);
    var release=Release.Parse(doc.RootElement,new Version(0,0,0))!;
    if(release.AssetId<=0)throw new Exception("missing asset ID");
    var file=await release.Download(null,default,Path.Combine(Path.GetTempPath(),"Тест обновления.exe"));
    Console.WriteLine($"Verified real download {release.Version}, {new FileInfo(file).Length} bytes");
    File.Delete(file);
    return;
}
if(args[0]=="--windows-update"){
    await UpdateTests.Windows();
    return;
}
foreach(var mode in Catalog.Modes){
    byte[] Read(string suffix)=>File.ReadAllBytes(Path.Combine(args[0],"tpp-"+mode+"_items"+suffix));
    var rows=Catalog.Parse(Read(""),Read("_ru"),Read("_en"));
    var c=new Catalog(JsonSerializer.Deserialize<Item[]>(JsonSerializer.SerializeToUtf8Bytes(rows))!);
    if(mode=="regular"&&args.Length>1)VisionTests.Run(c,args[1]);
    var guide=Guide.All[mode];var prefs=new Preferences();
    var g=guide.Goals.First(x=>x.Kind=="Каппа");
    var target=c.ById[g.Ids[0]];
    if(!prefs.Needs(target,guide).Contains("Каппа"))throw new Exception("goal");
    prefs.Set(g,g.Count);
    if(prefs.Needs(target,guide).Contains("Каппа"))throw new Exception("done");
    var ammo=c.Items.First(i=>i.Pack>0);
    if(!ammo.Extra(c,guide).Contains("Урон")||!c.Items.Any(i=>i.Info.Contains("Ресурс ключа")&&guide.Doors.ContainsKey(i.Id)))throw new Exception("ammo/key");
    var fixture=target with {Base=1000,Flea=1000,SellRate=.05,BuyRate=.05};
    if(fixture.Net(10,0)!=9000||fixture.Net(10,30)!=9300)throw new Exception("fee");
    var gpu=c.Identify("Graphics card")??throw new Exception("GPU missing");
    Console.WriteLine($"{mode} {rows.Length} {gpu.Ru} {gpu.Market} {gpu.Offers}");
    if(c.Identify("ВИДЕОКАРТА")!=gpu||gpu.Slots!=2||gpu.Best<=0||!c.Search("GPU").Contains(gpu)||
       c.Identify("zzz nonsense")!=null||rows.Any(i=>i.Banned&&i.Flea!=0)||rows.All(i=>i.Flea<=0))throw new Exception(mode);
    foreach(var group in c.Items.SelectMany(i=>new[]{(Name:i.Ru,Item:i),(Name:i.En,Item:i)}).GroupBy(x=>Catalog.Key(x.Name))){
        var unique=group.Select(x=>x.Item).Distinct().ToArray();
        if(c.MatchName(group.First().Name) is not {} m || (m.Variants??[m.Item]).Length!=unique.Length)throw new Exception("incomplete "+group.Key);
        if(c.Identify(group.First().Name)!=(unique.Length==1?unique[0]:null))throw new Exception(group.Key);
    }
    Console.WriteLine("Unique RU "+c.Items.Count(i=>c.Identify(i.Ru)==i)+" EN "+c.Items.Count(i=>c.Identify(i.En)==i));
    var gun=c.Identify("Colt M4A1 5.56x45 assault rifle")??throw new Exception("gun");
    if(c.Search("M4A1").First()!=gun)throw new Exception("weapon priority");
    foreach(var s in new[]{"M4A1 5.56x45","Штурмовая винтовка Colt М4А1 5,56х45","Colt M4A1 5.56x45 assault rifIe","Colt M4A1 5.56x45 assault rifle (30/30)"})
        if(c.Identify(s)!=gun)throw new Exception(s);
    if(Fragment.Resolve([new("Штурмовая",12,20,110,15),new("винтовка Colt",12,39,130,15),new("M4A1 5.56x45",12,58,136,15)],c,out _)?.Item!=gun)throw new Exception("wrapped");
    if(!c.Ambiguous("M4A1")||c.Identify("M4A1")!=null)throw new Exception("ambiguous");
    if(c.Identify("Colt M4A1 5.56x45 assault rifle SOPMOD II")==gun)throw new Exception("preset");
    if(c.Alternatives("M4A1")?.Variants?.Length!=3 || !c.Alternatives("M4A1")!.VariantText(true).Contains("Барахолка"))throw new Exception("three");
    if(c.Alternatives("ПП-19-01")?.VariantText(true).Contains("Барахолка")!=false)throw new Exception("many");
    if(c.Alternatives("Штык-нож")?.Variants?.Length!=2)throw new Exception("two");
    if(c.Alternatives("магазин Витязь 30")?.Variants?.Length!=2)throw new Exception("two magazines");
    var mag=c.Identify("PP-19-01 Vityaz 9x19 30-round magazine")??throw new Exception("mag");
    var puf=c.Identify("PP-19-01 Vityaz 9x19 PUFGUN SG-919 30 30-round magazine")??throw new Exception("puf");
    var knife=c.Identify("6Kh5 Bayonet")??throw new Exception("knife");
    var er=c.Identify("ER FULCRUM BAYONET")??throw new Exception("er");
    foreach(var (sample,expected) in new[]{
        ("Магазин на ЗО патронов 9х19 для ПП-19-О1 «Витязь» [30/30]",mag),
        ("Магазин 30 патронов 9x19 ПП-19-01 Витязь",mag),
        ("Магазин PUFGUN SG-919 З0 на 30 патронов 9х19 для ПП-19-01 Витязь",puf),
        ("Штык нож 6Х5",knife),("Штык-нож Изделие бх5",knife),
        ("Штык-нож ER FUICRUM ВАYОNЕТ",er),("Штык нож ER FULCRUM BAYONET (100%)",er)}){
        if(c.Identify(sample)!=expected)throw new Exception(sample+" -> "+c.Identify(sample));
    }
    if(Fragment.Resolve([new("Магазин на 30 патронов",16,18,191,15),new("9x19 для ПП-19-01",214,20,360,15),
        new("Витязь",161,40,218,14)],c,out _)?.Item!=mag)throw new Exception("split");
    if(c.Identify("Магазин на 20 патронов 9x19 для ПП-19-01 Витязь")==mag)throw new Exception("capacity");
}
