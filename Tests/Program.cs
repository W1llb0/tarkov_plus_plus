using System.Text.Json;
foreach(var mode in Catalog.Modes){
    byte[] Read(string suffix)=>File.ReadAllBytes(Path.Combine(args[0],"tpp-"+mode+"_items"+suffix));
    var rows=Catalog.Parse(Read(""),Read("_ru"),Read("_en"));
    var c=new Catalog(JsonSerializer.Deserialize<Item[]>(JsonSerializer.SerializeToUtf8Bytes(rows))!);
    var gpu=c.Identify("Graphics card")??throw new Exception("GPU missing");
    Console.WriteLine($"{mode} {rows.Length} {gpu.Ru} {gpu.Market} {gpu.Offers}");
    if(c.Identify("ВИДЕОКАРТА")!=gpu||gpu.Slots!=2||gpu.Best<=0||!c.Search("GPU").Contains(gpu)||
       c.Identify("zzz nonsense")!=null||rows.Any(i=>i.Banned&&i.Flea!=0)||rows.All(i=>i.Flea<=0))throw new Exception(mode);
}
