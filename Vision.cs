using System.Numerics;

record Reading(string Text,double X,double Y);
record Pick(int X,int Y,int W,int H,Item[] Candidates,int Qty,bool Confident,double Score);

class Vision{
    record Ref(Item Item,ulong[] Bits,ulong[] Mask,int Weight,float[] Pattern);
    static float[] Standardize(byte[] samples){
        float avg=(float)samples.Average(b=>(int)b);
        float norm=0;
        var result=new float[272];
        for(int i=0;i<samples.Length;i++){
            float v=samples[i]-avg;
            result[i]=v;norm+=v*v;
        }
        norm=MathF.Sqrt(norm);
        if(norm<28)return new float[272];
        for(int i=0;i<samples.Length;i++)result[i]/=norm;
        return result;
    }
    static double Similarity(Ref reference,(ulong[] Bits,ulong[] Mask,int Weight,float[] Pattern) patch){
        int shared=0,agree=0;
        for(int k=0;k<4;k++){
            ulong both=patch.Mask[k]&reference.Mask[k];
            shared+=BitOperations.PopCount(both);
            agree+=BitOperations.PopCount(both&~(patch.Bits[k]^reference.Bits[k]));
        }
        double edges=(3.0*agree-shared)/Math.Max(1,patch.Weight+reference.Weight);
        var acc=Vector<float>.Zero;
        for(int k=0;k<patch.Pattern.Length;k+=Vector<float>.Count)
            acc+=new Vector<float>(reference.Pattern,k)*new Vector<float>(patch.Pattern,k);
        return .39*edges+.61*Vector.Sum(acc);
    }
    readonly Dictionary<(int W,int H),List<Ref>> shapes=new();
    public Vision(Catalog catalog,Stream stream){
        using var r=new BinaryReader(stream);
        while(stream.Position<stream.Length){
            var id=Convert.ToHexString(r.ReadBytes(12)).ToLowerInvariant();
            ulong[] Block()=>[r.ReadUInt64(),r.ReadUInt64(),r.ReadUInt64(),r.ReadUInt64()];
            var bits=Block();var mask=Block();var pattern=Standardize(r.ReadBytes(272));
            if(!catalog.ById.TryGetValue(id,out var i))continue;
            var size=(i.Width,i.Height);
            if(!shapes.ContainsKey(size))shapes[size]=new();
            shapes[size].Add(new(i,bits,mask,mask.Sum(BitOperations.PopCount),pattern));
        }
    }

    // Estimate pitch from regularly spaced boundaries in a user-selected rectangle.
    public static (int cols,int rows) Estimate(byte[,] pixels){
        int w=pixels.GetLength(1),h=pixels.GetLength(0);
        var xs=new double[w];var ys=new double[h];
        for(int y=1;y<h;y++)for(int x=1;x<w;x++){
            xs[x]+=Math.Min(45,Math.Abs(pixels[y,x]-pixels[y,x-1]))/(double)h;
            ys[y]+=Math.Min(45,Math.Abs(pixels[y,x]-pixels[y-1,x]))/(double)w;
        }
        double Strength(double[] a,int n){
            if(n<=1)return 0;
            double sum=0;
            var cuts=Boundaries(a,n);
            for(int j=1;j<n;j++){
                int k=cuts[j];
                sum+=Math.Min(26,a[k]+.3*(a[k-1]+a[k+1]));
            }
            return sum/(n-1)*Math.Sqrt((n-1.0)/n);
        }
        var best=(cols:Math.Max(1,(int)Math.Round(w/63.0)),rows:Math.Max(1,(int)Math.Round(h/63.0)));
        double score=double.NegativeInfinity;
        for(int c=1;c<=Math.Min(24,w/34);c++){
            double pitch=w/(double)c;
            if(pitch>170)continue;
            int rows=Math.Max(1,(int)Math.Round(h/pitch));
            if(h/rows<20||rows>40)continue;
            double value=Strength(xs,c)+Strength(ys,rows)-3*Math.Abs(Math.Log(pitch/63))-2*Math.Abs(h-rows*pitch)/pitch;
            if(value>score){best=(c,rows);score=value;}
        }
        return best;
    }
    // Estimate both ends of each axis independently. A selection can start a few
    // pixels outside the grid and end a few pixels inside it.
    static int[] Boundaries(double[] edges,int cells){
        int length=edges.Length;
        int Point(int j,int start,int end)=>(int)Math.Round(start+(length+end-start)*(double)j/cells);
        int start=0,end=0;
        if(cells>=4&&length/cells>=20){
            double best=double.NegativeInfinity;
            int range=Math.Min(8,length/cells/5);
            for(int a=-range;a<=range;a++)for(int b=-range;b<=range;b++){
                double score=0;
                for(int j=1;j<cells;j++){
                    int k=Point(j,a,b);
                    score+=Math.Min(45,edges[k]+.5*(edges[k-1]+edges[k+1]));
                }
                score=score/(cells-1)-.23*(Math.Abs(a)+Math.Abs(b));
                if(score>best){best=score;start=a;end=b;}
            }
            if(best<1.6*edges.Average()+1){start=0;end=0;}
        }
        return Enumerable.Range(0,cells+1).Select(j=>Point(j,start,end)).ToArray();
    }
    public int[] Columns {get;private set;}=[];
    public int[] Rows {get;private set;}=[];
    public List<Pick> Match(byte[,] image,int cols,int rows,Reading[] words){
        int width=image.GetLength(1),height=image.GetLength(0);
        var sum=new long[height+1,width+1];
        var xs=new double[width];var ys=new double[height];
        for(int y=0;y<height;y++){
            long line=0;
            for(int x=0;x<width;x++){
                line+=image[y,x];sum[y+1,x+1]=line+sum[y,x+1];
                if(x>0)xs[x]+=Math.Min(45,Math.Abs(image[y,x]-image[y,x-1]))/(double)height;
                if(y>0)ys[y]+=Math.Min(45,Math.Abs(image[y,x]-image[y-1,x]))/(double)width;
            }
        }
        double dx=width/(double)cols,dy=height/(double)rows;
        var vx=Columns=Boundaries(xs,cols);var vy=Rows=Boundaries(ys,rows);
        int X(int x)=>vx[x];int Y(int y)=>vy[y];
        var proposals=new List<Pick>();
        var labelWords=words.Select(w=>(w.X,w.Y,Key:Catalog.Key(w.Text))).ToArray();
        for(int y=0;y<rows;y++)for(int x=0;x<cols;x++){
            var labels=labelWords.Where(l=>l.X>=X(x)&&l.X<X(x+1)&&l.Y>=Y(y)-2&&l.Y<Y(y)+dy*.32&&l.Key.Length>=2).Select(l=>l.Key).ToArray();
            foreach(var pair in shapes){
                var (w,h)=pair.Key;
                if(w<1||h<1)continue;
                for(int rot=0;rot<(w==1&&h==1?1:3);rot++){
                    int cw=rot==0?w:h,ch=rot==0?h:w;
                    if(x+cw>cols||y+ch>rows)continue;
                    var left=X(x);var up=Y(y);var widthPx=X(x+cw)-left;var heightPx=Y(y+ch)-up;
                    var patch=Describe(sum,left,up,widthPx,heightPx,rot);
                    int weight=patch.Weight;
                    if(weight<20&&labels.Length==0)continue;
                    var shortlist=new List<(Ref Reference,double Score,bool Text)>(14);
                    foreach(var reference in pair.Value){
                        double score=Similarity(reference,patch);
                        bool text=labels.Length>0&&reference.Item.Aliases.Any(a=>a.Length>=2&&labels.Contains(a));
                        if(text)score+=.16;
                        if(score<.24||shortlist.Count>=12&&score<=shortlist[^1].Score)continue;
                        int pos=shortlist.Count;
                        while(pos>0&&shortlist[pos-1].Score<score)pos--;
                        shortlist.Insert(pos,(reference,score,text));
                        if(shortlist.Count>12)shortlist.RemoveAt(12);
                    }
                    if(shortlist.Count==0)continue;
                    // Recheck likely matches with small offsets to tolerate imprecise selection.
                    int step=Math.Clamp((int)Math.Round(dx*.036),1,4);
                    for(int oy=-step;oy<=step;oy+=step)for(int ox=-step;ox<=step;ox+=step){
                        if(ox==0&&oy==0)continue;
                        var shifted=Describe(sum,left+ox,up+oy,widthPx,heightPx,rot);
                        for(int n=0;n<shortlist.Count;n++){
                            var entry=shortlist[n];
                            double score=Similarity(entry.Reference,shifted)+(entry.Text?.16:0)-.014;
                            if(score>entry.Score)shortlist[n]=(entry.Reference,score,entry.Text);
                        }
                    }
                    var top=shortlist.OrderByDescending(s=>s.Score).Take(3).Select(s=>(s.Reference.Item,s.Score,s.Text)).ToList();
                    var first=top[0];
                    if(first.Score<(first.Text?.46:.57))continue;
                    double gap=top.Count==1?first.Score-.42:first.Score-top[1].Score;
                    bool confident=first.Score>=(first.Text?.85:.875)&&gap>.095&&weight>32;
                    var quantities=words.Where(t=>t.X>X(x+cw)-dx*.75&&t.X<X(x+cw)&&t.Y>Y(y+ch)-dy*.36&&t.Y<Y(y+ch))
                        .Select(t=>int.TryParse(t.Text,out var n)?n:0).Where(n=>n>0&&n<=first.Item.Stack).Distinct().ToArray();
                    int qty=quantities.Length==1?quantities[0]:1;
                    if(first.Item.Stack>1)confident=false;
                    proposals.Add(new(x,y,cw,ch,top.Select(t=>t.Item).ToArray(),qty,confident,first.Score));
                }
            }
        }
        var accepted=new List<Pick>();
        foreach(var p in proposals.OrderByDescending(p=>p.Score)){
            if(accepted.Any(a=>a.X<p.X+p.W&&a.X+a.W>p.X&&a.Y<p.Y+p.H&&a.Y+a.H>p.Y))continue;
            accepted.Add(p);
        }
        return accepted.OrderBy(p=>p.Y).ThenBy(p=>p.X).ToList();
    }
    static (ulong[] Bits,ulong[] Mask,int Weight,float[] Pattern) Describe(long[,] sum,int left,int top,int width,int height,int rot){
        var bits=new ulong[4];var mask=new ulong[4];
        int w=rot==0?width:height,h=rot==0?height:width;
        var graySamples=new byte[272];
        int x0=Math.Max(1,(int)Math.Round(2.0*w/(Math.Max(1,Math.Round(w/63.0))*63))),y0=(int)(h*.19),y1=(int)(h*.83);
        int X(int i)=>x0+(int)Math.Round((w-2*x0)*i/17.0);
        int Y(int i)=>y0+(int)Math.Round((y1-y0)*i/16.0);
        int count=0;
        for(int y=0;y<16;y++){
            int last=0;
            for(int x=0;x<17;x++){
                int l=X(x),r=X(x+1),t=Y(y),b=Y(y+1);
                if(rot==1)(l,r,t,b)=(h-b,h-t,l,r);
                if(rot==2)(l,r,t,b)=(t,b,w-r,w-l);
                l+=left;r+=left;t+=top;b+=top;
                l=Math.Clamp(l,0,sum.GetLength(1)-2);r=Math.Clamp(r,l+1,sum.GetLength(1)-1);
                t=Math.Clamp(t,0,sum.GetLength(0)-2);b=Math.Clamp(b,t+1,sum.GetLength(0)-1);
                int n=Math.Max(1,(r-l)*(b-t));
                int gray=(int)((sum[b,r]-sum[t,r]-sum[b,l]+sum[t,l]+n/2)/n);
                graySamples[y*17+x]=(byte)gray;
                if(x>0){
                    int j=256-y*16-x;
                    if(gray>last)bits[j/64]|=1UL<<(j%64);
                    if(Math.Abs(gray-last)>=4){mask[j/64]|=1UL<<(j%64);count++;}
                }
                last=gray;
            }
        }
        return (bits,mask,count,Standardize(graySamples));
    }
}
