using System.Text.Json;

record Goal(string Code,string Kind,string Target,string[] Ids,int Count,bool Fir);
record Guide(Goal[] Goals,Dictionary<string,string> Doors){
    public static readonly Dictionary<string,Guide> All=JsonSerializer.Deserialize<Dictionary<string,Guide>>(
        typeof(Guide).Assembly.GetManifestResourceStream("Goals.json")!)!;
}
class Preferences{
    public HashSet<string> Favorites{get;set;}=new();
    public int[] Thresholds{get;set;}=[10000,25000,50000,100000];
    public int[] Colors{get;set;}=[0xf2f5f5,0x90ee90,0x87cefa,0xdda0dd,0xf7c367];
    public int Discount{get;set;}
    public Dictionary<string,int> Saved{get;set;}=new();
    public int Have(Goal g)=>Math.Clamp(Saved.GetValueOrDefault(g.Code),0,g.Count);
    public void Set(Goal g,int value)=>Saved[g.Code]=Math.Clamp(value,0,g.Count);
    public static Preferences Load(string file){
        try{return JsonSerializer.Deserialize<Preferences>(File.ReadAllBytes(file))??new();}
        catch(Exception){return new();}
    }
    public void Save(string file){
        File.WriteAllBytes(file+".tmp",JsonSerializer.SerializeToUtf8Bytes(this));
        File.Move(file+".tmp",file,true);
    }
    public string Needs(Item i,Guide guide){
        var goals=guide.Goals.Where(g=>g.Ids.Contains(i.Id)&&Have(g)<g.Count).OrderBy(g=>g.Kind=="Каппа"?0:1).ToList();
        if(goals.Count==0)return "";
        return string.Join("\n",goals.Take(3).Select(g=>$"★ {g.Kind} · {g.Target} — ещё {g.Count-Have(g)}{(g.Fir?" (из рейда)":"")}"))+
            (goals.Count>3?$"\nЕщё целей: {goals.Count-3}":"");
    }
}
partial record Item{
    public string Id{get;init;}="";
    public int Width{get;init;}=1;
    public int Height{get;init;}=1;
    public int Stack{get;init;}=1;
    public string Info{get;init;}="";
    public string PackId{get;init;}="";
    public int Pack{get;init;}
    public int Base{get;init;}
    public double SellRate{get;init;}
    public double BuyRate{get;init;}
    public long Fee(int q,int discount){
        if(Flea<=0||Base<=0)return 0;
        var log=Math.Log10((double)Flea/Base);
        static double Factor(double n)=>Math.Pow(4,n>0?Math.Pow(n,1.08):n);
        return (long)Math.Ceiling(Math.Ceiling((Base*SellRate*Factor(-log)+Flea*BuyRate*Factor(log))*q)*(100-discount)/100);
    }
    public long Net(int q,int discount)=>Flea*(long)q-Fee(q,discount);
    public long Profit(int q,int discount)=>Math.Max(Net(q,discount),Best*(long)q);
    public int PerSlot(int discount)=>(int)(Profit(1,discount)/Slots);
    public string Sale(int q,int discount){
        long net=Net(q,discount),trader=(long)Best*q;
        var flea=Flea>0?$"Барахолка   {Money((long)Flea*q)}  −  {Money(Fee(q,discount))} ≈ {Money(net)}":$"Барахолка   {Market}";
        var dealer=Best>0?$"{Trader}   {Money(trader)}":"Торговцы   —";
        if(net>trader)flea="✓  "+flea;
        else if(trader>0)dealer="✓  "+dealer;
        return (q>1?$"За 1 шт.   {Money(Flea>0?Flea:Best)}  × {q}\n":"")+flea+"\n"+dealer;
    }
    public string Extra(Catalog catalog,Guide guide){
        var details=new List<string>();
        if(Info!="")details.Add(Info);
        if(guide.Doors.TryGetValue(Id,out var door))details.Add(door.Trim(' ','/'));
        if(Pack>0&&catalog.ById.TryGetValue(PackId,out var ammo)){
            details.Add($"{Pack} шт. · {ammo.Ru}\n{ammo.Info}");
            if(ammo.Best>0)details.Add($"Россыпью · {ammo.Trader}   {Money((long)ammo.Best*Pack)}");
            if(ammo.Flea>0)details.Add($"Россыпью до комиссии ≈ {Money((long)ammo.Flea*Pack)}");
        }
        return string.Join("\n",details);
    }
}
