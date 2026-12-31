using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;

readonly record struct RaidShot(float X,float Z,float DX,float DZ,float Y=0){
    const string N=@"(-?[0-9]{1,6}(?:\.[0-9]{1,10})?)", Sep=@",\s*";
    static readonly Regex Pattern=new(@"^(\d{4}-\d\d-\d\d\[\d\d-\d\d\])_"+
        N+Sep+N+Sep+N+"_"+N+Sep+N+Sep+N+Sep+N+@"_-?[0-9]+(?:\.[0-9]+)?(?: \(\d+\))?\.png$",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
    static readonly JsonElement Maps=ReadMaps();
    static JsonElement ReadMaps(){
        using var s=typeof(RaidShot).Assembly.GetManifestResourceStream("Atlas.bounds.json");
        return JsonSerializer.Deserialize<JsonElement>(s!);
    }
    public static RaidShot? Parse(string name,DateTime local){
        var m=Pattern.Match(name);
        if(!m.Success||!DateTime.TryParseExact(m.Groups[1].Value,"yyyy-MM-dd'['HH-mm']'",CultureInfo.InvariantCulture,
            DateTimeStyles.None,out var time)||Math.Abs((time-local).TotalSeconds)>90)return null;
        float V(int i)=>float.Parse(m.Groups[i].Value,CultureInfo.InvariantCulture);
        var q=new Quaternion(V(5),V(6),V(7),V(8));
        if(Math.Abs(q.LengthSquared()-1)>.01f)return null;
        var f=Vector3.Transform(Vector3.UnitZ,Quaternion.Normalize(q));
        if(f.X*f.X+f.Z*f.Z<.00001f)return null;
        return new(V(2),V(4),f.X,f.Z,V(3));
    }
    public static (float,float) Extents(string key){
        var m=Maps.GetProperty(key);
        var b=m.GetProperty("bounds");
        var x=Math.Abs(b[1][0].GetSingle()-b[0][0].GetSingle());
        var z=Math.Abs(b[1][1].GetSingle()-b[0][1].GetSingle());
        return m.GetProperty("rotation").GetInt32()==90?(z,x):(x,z);
    }
    public int FloorAt(string key){
        int level=0;
        static bool Inside(float value,float a,float b)=>value>=Math.Min(a,b)&&value<=Math.Max(a,b);
        foreach(var layer in Maps.GetProperty(key).GetProperty("layers").EnumerateArray()){
            var range=layer[1];
            if(Y<range[0].GetSingle()||Y>=range[1].GetSingle())continue;
            var boxes=layer[2];
            if(boxes.ValueKind!=JsonValueKind.Null){
                bool match=false;
                foreach(var box in boxes.EnumerateArray()){
                    if(Inside(X,box[0][0].GetSingle(),box[1][0].GetSingle())&&Inside(Z,box[0][1].GetSingle(),box[1][1].GetSingle()))match=true;
                }
                if(!match)continue;
            }
            level=layer[0].GetInt32();
        }
        return level;
    }
    // Same transforms as tools/markers.mjs. Project the forward vector into map space too.
    public (float U,float V,float DU,float DV)? Project(string key){
        var map=Maps.GetProperty(key);
        var b=map.GetProperty("bounds");
        float x=b[0][0].GetSingle(),z=b[0][1].GetSingle();
        float w=b[1][0].GetSingle()-x,h=b[1][1].GetSingle()-z;
        float u=(X-x)/w,v=(Z-z)/h,du=DX/w,dv=DZ/h;
        if(map.GetProperty("rotation").GetInt32()==90)(u,v,du,dv)=(1-v,u,-dv,du);
        if(key=="the-lab")(u,v,du,dv)=((Z*3.25f+1433)/720,(X*3+873)/586,DZ*3.25f/720,DX*3/586);
        return u>=0&&u<=1&&v>=0&&v<=1?(u,v,du,dv):null;
    }
    public static async Task<bool> RemoveNew(string path,DateTime startedUtc,CancellationToken cancel){
        for(int i=0;i<32;i++){
            await Task.Delay(150,cancel);
            try{
                var file=new FileInfo(path);
                if(!file.Exists||file.CreationTimeUtc<startedUtc||file.Attributes.HasFlag(FileAttributes.ReparsePoint)
                    ||Parse(file.Name,file.CreationTime)==null)return false;
                if(file.Length==0)continue;
                cancel.ThrowIfCancellationRequested();
                // Exclusive access fails while EFT is still writing. No image bytes read or copied.
                using var handle=File.OpenHandle(path,FileMode.Open,FileAccess.Read,FileShare.None,FileOptions.DeleteOnClose);
                return true;
            }catch(IOException){}catch(UnauthorizedAccessException){return false;}
        }
        return false;
    }
}
