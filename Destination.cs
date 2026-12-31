using System.Text.Json;

sealed record Destination(string Type,string Name,string Info,bool Exit,int Floor,float U,float V,float X,float Z,int Modes,string Hint,float? Height){
    static readonly Lazy<Dictionary<string,Destination[]>> Data=new(()=>{
        using var s=typeof(Destination).Assembly.GetManifestResourceStream("Atlas.destinations.json");
        return JsonSerializer.Deserialize<Dictionary<string,Destination[]>>(s!)!;
    });
    public static Destination[] For(string key,int mode)=>Data.Value[key].Where(d=>(d.Modes&(1<<mode))!=0).ToArray();
    public string Level=>Floor switch{0=>"",<0=>" · подземный уровень "+(-Floor),_=>" · этаж "+Floor};
    public string Kind=>Type switch{"exit"=>"Выход","lock"=>"Дверь","power"=>"Питание","route"=>Info=="Маршрут БТР"?"БТР":"Переход","danger"=>"Опасность",_=>"Задание"};
    static string Clean(string s)=>new(s.ToLowerInvariant().Replace('ё','е').Replace('d','д').Where(char.IsLetterOrDigit).ToArray());
    public static IEnumerable<Destination> Find(Destination[] data,string text,RaidShot? fix){
        var terms=text.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(Clean).Where(x=>x.Length>0).ToArray();
        return data.Where(d=>d.Type!="danger"&&terms.All(t=>Clean(d.Kind+" "+d.Name+" "+d.Info+" "+d.Hint).Contains(t)))
            .OrderByDescending(d=>terms.Length>0&&Clean(d.Name).StartsWith(terms[0]))
            .ThenByDescending(d=>d.Exit).ThenBy(d=>fix is {} f?d.Guide(f).Meters:0).ThenBy(d=>d.Name);
    }
    public (float Meters,float Angle) Guide(RaidShot fix){
        float x=X-fix.X,z=Z-fix.Z;
        return (MathF.Sqrt(x*x+z*z), MathF.Atan2(x*fix.DZ-z*fix.DX,x*fix.DX+z*fix.DZ)*180/MathF.PI);
    }
    public string Vertical(RaidShot? fix){
        string level=Floor<0?"Подвал":Floor>0?Floor+" эт.":"";
        if(fix is not {} f||Height is not float y||Math.Abs(y-f.Y)<2.5)return level;
        return (y>f.Y?"↑ ":"↓ ")+Math.Abs(y-f.Y).ToString("0")+" м"+(Floor>0?" "+Floor+" эт.":"");
    }
    public string Bearing(RaidShot fix){
        var (meters,angle)=Guide(fix);
        var a=Math.Abs(angle);
        string turn=meters<3?"У точки":a<6?"Прямо":a>174?"Развернись":(angle>0?"Вправо ":"Влево ")+$"{a:0}°";
        return $"{turn}  ·  ≈{meters:0} м по прямой";
    }
}
