using System.Text.Json;
foreach(var mode in Catalog.Modes){
    byte[] Read(string suffix)=>File.ReadAllBytes(Path.Combine(args[0],"tpp-"+mode+"_items"+suffix));
    var rows=Catalog.Parse(Read(""),Read("_ru"),Read("_en"));
    var c=new Catalog(JsonSerializer.Deserialize<Item[]>(JsonSerializer.SerializeToUtf8Bytes(rows))!);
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
}
