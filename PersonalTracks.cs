using System.Text.Json;

// Only explicitly recorded, forward travel. Never connect different tracks by proximity.
sealed class PersonalTracks {
    readonly string file;
    readonly List<List<WalkPoint>> trails=[];
    readonly float width,height;
    List<WalkPoint>? recording;
    long last;
    public bool Recording=>recording!=null;
    public PersonalTracks(string key,string dir){
        file=Path.Combine(dir,key+".json");
        (width,height)=RaidShot.Extents(key);
        try{
            if(File.Exists(file)&&new FileInfo(file).Length<=4000000)
                trails=JsonSerializer.Deserialize<List<List<WalkPoint>>>(File.ReadAllText(file))??[];
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){}
    }
    public void Begin(){recording=[];last=0;}
    public bool Finish(){
        var track=recording;recording=null;
        if(track==null||track.Count<2)return false;
        trails.Add(track);
        while(trails.Count>30)trails.RemoveAt(0);
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file+".tmp",JsonSerializer.Serialize(trails));
            File.Move(file+".tmp",file,true);return true;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){return false;}
    }
    public bool Clear(){
        try{File.Delete(file);}catch(DirectoryNotFoundException){}catch(Exception e) when(e is IOException or UnauthorizedAccessException){return false;}
        trails.Clear();recording=null;return true;
    }
    float Distance(WalkPoint a,WalkPoint b){
        float x=(a.U-b.U)*width,y=(a.V-b.V)*height;
        return MathF.Sqrt(x*x+y*y);
    }
    public bool Append(WalkPoint p,long now){
        if(recording==null)return true;
        if(recording.Count>0){
            float gap=Distance(recording[^1],p);
            if(gap>7||now-last>15000||recording.Count>=1800)return false;
            last=now;
            if(gap<.35f&&p.Floor==recording[^1].Floor)return true;
        }
        recording.Add(p);last=now;return true;
    }
    public WalkPath? Follow(WalkPoint start,Destination d){
        WalkPoint finish=new(d.U,d.V,d.Floor,2);
        WalkPath? best=null;
        foreach(var line in trails){
            if(line==null)continue;
            int first=-1;float length=0;
            for(int i=0;i<line.Count;i++){
                var p=line[i];
                if(p.Floor==start.Floor&&Distance(p,start)<1.6f){first=i;length=0;continue;}
                if(first<0)continue;
                length+=Distance(line[i-1],p);
                if(p.Floor!=finish.Floor||Distance(p,finish)>1.6f||best!=null&&length>=best.Meters)continue;
                var points=line.GetRange(first,i-first+1).ToArray();
                int change=Array.FindIndex(points,q=>q.Floor!=start.Floor);
                string hint=change>0?"Трек · "+(points[change].Floor>start.Floor?"↑ ":"↓ ")+BuildingRoute.Label(points[change].Floor):"По треку";
                best=new(points,length,change>0?change-1:points.Length-1,$"{hint} · ≈{length:0} м",change);
            }
        }
        return best;
    }
}
