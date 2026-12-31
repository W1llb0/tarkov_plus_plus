using System.IO.Compression;

readonly record struct WalkPoint(float U,float V,int Floor,byte Surface);
sealed record WalkPath(WalkPoint[] Points,float Meters,int Next,string Hint,int Transition);
sealed class BuildingRoute {
    public readonly int Width,Height;
    public readonly int[] Levels;
    public readonly byte[][] Cells;
    readonly float sx,sy;
    readonly int area;
    public BuildingRoute(int width,int height,int[] levels,byte[][] cells,float metersX,float metersZ){
        Width=width;Height=height;Levels=levels;Cells=cells;area=Width*Height;
        sx=metersX/Width;sy=metersZ/Height;
    }
    public static BuildingRoute? Open(string key){
        using var s=typeof(BuildingRoute).Assembly.GetManifestResourceStream("Atlas."+key+".nav");
        if(s==null)return null;
        using var gz=new GZipStream(s,CompressionMode.Decompress);
        using var br=new BinaryReader(gz);
        List<int> levels=[];List<byte[]> cells=[];
        int w=0,h=0;
        while(true){
            int level;
            try{level=br.ReadInt32();}catch(EndOfStreamException){break;}
            levels.Add(level);w=br.ReadInt32();h=br.ReadInt32();
            byte[] data=new byte[w*h];gz.ReadExactly(data);cells.Add(data);
        }
        var (x,z)=RaidShot.Extents(key);
        return new(w,h,levels.ToArray(),cells.ToArray(),x,z);
    }
    public static string Label(int level,string key="")=>level switch{
        -1=>"Подвал",0 when key=="interchange"=>"Паркинг",0 when key=="the-lab"=>"1 этаж",
        1 when key=="the-lab"=>"2 этаж",0=>"1 этаж",_=>level+" этаж"};
    static bool Free(byte cell)=>cell is 1 or 2 or 3;
    int Near(float u,float v,int level,float radius){
        int l=Array.IndexOf(Levels,level);
        if(l<0)return -1;
        int x=(int)(u*Width),y=(int)(v*Height),best=-1;
        float limit=radius*radius;
        int r=(int)Math.Ceiling(radius/Math.Min(sx,sy));
        for(int j=Math.Max(0,y-r);j<=Math.Min(Height-1,y+r);j++)
        for(int i=Math.Max(0,x-r);i<=Math.Min(Width-1,x+r);i++){
            int p=j*Width+i;
            if(!Free(Cells[l][p]))continue;
            float dx=(i-x)*sx,dz=(j-y)*sy,d=dx*dx+dz*dz;
            if(d<=limit){limit=d;best=l*area+p;}
        }
        return best;
    }
    public WalkPath? Find(float u,float v,int floor,Destination goal,CancellationToken cancel){
        int start=Near(u,v,floor,1.3f),end=Near(goal.U,goal.V,goal.Floor,goal.Type=="lock"?1.5f:1.1f);
        if(start<0||end<0)return null;
        int targetLevel=end/area,tx=end%Width,ty=end%area/Width;
        if(targetLevel!=start/area&&Levels.Where((_,i)=>i>=Math.Min(start/area,targetLevel)&&i<=Math.Max(start/area,targetLevel)).Any(l=>!Cells[Array.IndexOf(Levels,l)].Contains((byte)3)))return null;
        var queue=new PriorityQueue<int,float>();
        var seen=new Dictionary<int,(int Parent,float Cost,bool Closed)>();
        seen[start]=(start,0,false);queue.Enqueue(start,0);
        float diagonal=MathF.Sqrt(sx*sx+sy*sy);
        while(queue.TryDequeue(out int id,out _)&&seen.Count<300000){
            cancel.ThrowIfCancellationRequested();
            var node=seen[id];if(node.Closed)continue;
            seen[id]=(node.Parent,node.Cost,true);
            if(id==end){
                List<WalkPoint> line=[];
                for(int at=id;;at=seen[at].Parent){
                    int f=at/area,p=at%area;
                    line.Add(new((p%Width+.5f)/Width,(p/Width+.5f)/Height,Levels[f],Cells[f][p]));
                    if(at==start)break;
                }
                line.Reverse();
                return Describe(line.ToArray(),node.Cost,goal);
            }
            int l=id/area,pos=id%area,x=pos%Width,y=pos/Width;
            var grid=Cells[l];
            void Visit(int f,int i,int j,float cost){
                int to=f*area+j*Width+i;
                float next=node.Cost+cost;
                if(seen.TryGetValue(to,out var old)&&(old.Closed||old.Cost<=next))return;
                float dx=(tx-i)*sx,dz=(ty-j)*sy;
                seen[to]=(id,next,false);
                queue.Enqueue(to,next+1.12f*MathF.Sqrt(dx*dx+dz*dz)+Math.Abs(f-targetLevel)*4);
            }
            for(int j=Math.Max(y-1,0);j<=Math.Min(y+1,Height-1);j++)
            for(int i=Math.Max(x-1,0);i<=Math.Min(x+1,Width-1);i++){
                if(i==x&&j==y||!Free(grid[j*Width+i]))continue;
                if(i!=x&&j!=y&&(!Free(grid[y*Width+i])||!Free(grid[j*Width+x])))continue;
                Visit(l,i,j,i==x?sy:j==y?sx:diagonal);
            }
            if(grid[pos]==3){
                foreach(int f in new[]{l-1,l+1})if(f>=0&&f<Cells.Length&&Cells[f][pos]==3)Visit(f,x,y,4);
            }
        }
        return null;
    }
    WalkPath Describe(WalkPoint[] path,float length,Destination goal){
        int next=path.Length-1,change=-1;float meters=0;
        string label=goal.Type=="lock"?"К двери":"К цели";
        for(int i=1;i<path.Length;i++){
            var a=path[i-1];var b=path[i];
            if(b.Floor!=a.Floor){
                change=i;
                if(next==path.Length-1){
                    next=i-1;label=(b.Floor>a.Floor?"Лестница ↑ ":"Лестница ↓ ")+Label(b.Floor);
                }
                break;
            }
            float dx=(b.U-a.U)*Width*sx,dy=(b.V-a.V)*Height*sy;
            if(next==path.Length-1)meters+=MathF.Sqrt(dx*dx+dy*dy);
            if(next==path.Length-1&&meters>1.2f&&(a.Surface==1)!=(b.Surface==1)){
                label=a.Surface==1?"Вход":"Выход из здания";next=i;
            }
        }
        if(change<0&&next==path.Length-1)meters=length;
        string hint=$"{label} · {meters:0} м";
        if(next<path.Length-1)hint+=$"   /   путь ≈{length:0} м";
        return new(path,length,next,hint,change);
    }
}
