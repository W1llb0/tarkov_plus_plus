using System.Net;
using System.Text.Json;

record Item(string Ru, string En, string[] Aliases, int Slots, int Flea, bool Banned,
            DateTimeOffset? Updated, string Trader, int Best, string Offers,bool Gun=false)
{
    public int Slot => Math.Max(Flea, Best) / Slots;
    public string Market => Banned ? "Запрещено" : Flea > 0 ? Money(Flea) : "Нет цены";
    public static string Money(int n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ') + " ₽";
    public override string ToString() => Ru;
}

partial class Catalog(Item[] rows)
{
    public static readonly string[] Modes = ["regular", "pve", "pvp-season"];
    static readonly Dictionary<string,string> Names = new(){
        ["54cb50c76803fa8b248b4571"]="Прапор",["54cb57776803fa99248b456e"]="Терапевт",
        ["579dc571d53a0658a154fbec"]="Скупщик",["58330581ace78e27b8b10cee"]="Лыжник",
        ["5935c25fb3acc3127c3d8cd9"]="Миротворец",["5a7c2eca46aef81a7ca2145d"]="Механик",
        ["5ac3b934156ae10c4430e83c"]="Барахольщик",["5c0647fdd443bc2504c2d371"]="Егерь",
        ["6617beeaa9cfa777ca915b7c"]="Реф"};
    public readonly Item[] Items = rows;
    public static string Key(string s) => new string(s.ToLowerInvariant().Replace('ё','е').Where(char.IsLetterOrDigit).ToArray());
    readonly Dictionary<string,Item?> exact = rows.SelectMany(i=>new[]{i.Ru,i.En}.Select(n=>(Key(n),i)))
        .GroupBy(x=>x.Item1).ToDictionary(g=>g.Key,g=>g.Select(x=>x.i).Distinct().Count()==1?g.First().i:null);

    public IEnumerable<Item> Search(string s){
        var k=Fold(Key(s));
        return Items.Where(i=>searchIndex[i].Any(a=>a.Contains(k))).OrderByDescending(i=>searchIndex[i].Contains(k)).ThenByDescending(i=>i.Gun).ThenBy(i=>i.Ru.Length).Take(40);
    }

    public static Item[] Parse(byte[] raw,byte[] ru,byte[] en){
        using var doc=JsonDocument.Parse(raw);
        static Dictionary<string,string> Lang(byte[] b){
            using var d=JsonDocument.Parse(b);
            return d.RootElement.GetProperty("data").Deserialize<Dictionary<string,string>>()!;
        }
        var r=Lang(ru); var e=Lang(en);
        var list=new List<Item>();
        foreach(var entry in doc.RootElement.GetProperty("data").GetProperty("items").EnumerateObject()){
            var v=entry.Value;
            if(!v.TryGetProperty("name",out var n)||!v.TryGetProperty("shortName",out var sn))continue;
            string name=n.GetString()!,shortName=sn.GetString()!;
            var a=r.GetValueOrDefault(name)??e.GetValueOrDefault(name);
            if(string.IsNullOrWhiteSpace(a))continue;
            var b=e.GetValueOrDefault(name)??a;
            var aliases=new[]{a,b,r.GetValueOrDefault(shortName)??"",e.GetValueOrDefault(shortName)??""}
                        .Select(Key).Where(x=>x.Length>0).Distinct().ToArray();
            bool gun=v.GetProperty("types").EnumerateArray().Any(t=>t.GetString()=="gun");
            if(gun){
                var models=new List<string>();
                foreach(var (title,shortTitle) in new[]{(a,r.GetValueOrDefault(shortName)),(b,e.GetValueOrDefault(shortName))}){
                    if(string.IsNullOrWhiteSpace(shortTitle))continue;
                    var pos=title.IndexOf(shortTitle,StringComparison.OrdinalIgnoreCase);
                    if(pos<0)continue;
                    var tail=title[(pos+shortTitle.Length)..].Trim().Split(' ')[0];
                    if(tail.Any(char.IsDigit))models.Add(Key(shortTitle+tail));
                }
                aliases=aliases.Concat(models).Distinct().ToArray();
            }
            var offers=v.GetProperty("sellToTrader").EnumerateArray()
                .Select(o=>(Who:Names.GetValueOrDefault(o.GetProperty("trader").GetString()!,"Торговец"),
                    Rub:o.GetProperty("priceRUB").Deserialize<int?>()??0,
                    Native:o.GetProperty("price").ToString(),Currency:o.GetProperty("currency").GetString()))
                .Where(o=>o.Rub>0).OrderByDescending(o=>o.Rub).ToArray();
            bool banned=v.GetProperty("types").EnumerateArray().Any(t=>t.GetString()=="noFlea");
            var best=offers.FirstOrDefault();
            list.Add(new(a,b,aliases,Math.Max(1,v.GetProperty("width").GetInt32()*v.GetProperty("height").GetInt32()),
                banned?0:v.GetProperty("lastLowPrice").Deserialize<int?>()??0,banned,
                v.GetProperty("updated").Deserialize<DateTimeOffset?>(),best.Who??"Торговцы",best.Rub,
                string.Join("   ·   ",offers.Select(o=>o.Who+" "+(o.Currency=="RUB"?Item.Money(o.Rub):o.Native+" "+o.Currency))),gun));
        }
        if(list.Count<100)throw new InvalidDataException("Каталог неполный");
        return list.ToArray();
    }
    static readonly HttpClient Http=new(new HttpClientHandler{AutomaticDecompression=DecompressionMethods.All}){
        BaseAddress=new Uri("https://json.tarkov.dev/"),Timeout=TimeSpan.FromSeconds(80)};
    public static async Task<Catalog> Fetch(string mode,string file){
        var data=await Task.WhenAll(new[]{"items","items_ru","items_en"}.Select(p=>Http.GetByteArrayAsync(mode+"/"+p)));
        var rows=Parse(data[0],data[1],data[2]);
        await File.WriteAllBytesAsync(file+".tmp",JsonSerializer.SerializeToUtf8Bytes(rows));
        File.Move(file+".tmp",file,true);
        return new(rows);
    }
}
