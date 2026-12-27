using System.Numerics;

record Reading(string Text,double X,double Y);
record Pick(int X,int Y,int W,int H,Item[] Candidates,int Qty,bool Confident,double Score);

class Vision{
    record Ref(Item Item,ulong[] Bits,ulong[] Mask,int Weight);
    readonly Dictionary<(int W,int H),List<Ref>> shapes=new();
    public Vision(Catalog catalog,Stream stream){
        using var r=new BinaryReader(stream);
        while(stream.Position<stream.Length){
            var id=Convert.ToHexString(r.ReadBytes(12)).ToLowerInvariant();
            ulong[] Block()=>[r.ReadUInt64(),r.ReadUInt64(),r.ReadUInt64(),r.ReadUInt64()];
            var bits=Block();var mask=Block();
            if(!catalog.ById.TryGetValue(id,out var i))continue;
            var size=(i.Width,i.Height);
            if(!shapes.ContainsKey(size))shapes[size]=new();
            shapes[size].Add(new(i,bits,mask,mask.Sum(BitOperations.PopCount)));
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
            for(int j=1;j<n;j++){
                int k=j*a.Length/n;
                sum+=Math.Min(25,Enumerable.Range(k-3,7).Max(i=>a[i]));
            }
            return sum/(n-1);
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
    public List<Pick> Match(byte[,] image,int cols,int rows,Reading[] words){
        int width=image.GetLength(1),height=image.GetLength(0);
        var sum=new long[height+1,width+1];
        for(int y=0;y<height;y++){
            long line=0;
            for(int x=0;x<width;x++){line+=image[y,x];sum[y+1,x+1]=line+sum[y,x+1];}
        }
        double dx=width/(double)cols,dy=height/(double)rows;
        int X(int x)=>(int)Math.Round(x*dx);int Y(int y)=>(int)Math.Round(y*dy);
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
                    var (bits,mask,weight)=Describe(sum,X(x),Y(y),X(x+cw)-X(x),Y(y+ch)-Y(y),rot);
                    if(weight<25&&labels.Length==0)continue;
                    var top=new List<(Item Item,double Score,bool Text)>(4);
                    foreach(var reference in pair.Value){
                        int shared=0,agree=0;
                        for(int k=0;k<4;k++){
                            ulong both=mask[k]&reference.Mask[k];
                            shared+=BitOperations.PopCount(both);
                            agree+=BitOperations.PopCount(both&~(bits[k]^reference.Bits[k]));
                        }
                        double score=(3.0*agree-shared)/Math.Max(1,weight+reference.Weight);
                        bool text=labels.Length>0&&reference.Item.Aliases.Any(a=>a.Length>=2&&labels.Contains(a));
                        if(text)score+=.24;
                        if(score<.43&&(!text||score<.34))continue;
                        int pos=top.FindIndex(e=>score>e.Score);
                        if(pos<0)pos=top.Count;
                        if(pos<3){top.Insert(pos,(reference.Item,score,text));if(top.Count>3)top.RemoveAt(3);}
                    }
                    if(top.Count==0)continue;
                    var first=top[0];
                    double gap=top.Count==1?first.Score-.42:first.Score-top[1].Score;
                    bool confident=first.Score>=(first.Text?.74:.795)&&gap>.09&&weight>32;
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
    static (ulong[],ulong[],int) Describe(long[,] sum,int left,int top,int width,int height,int rot){
        var bits=new ulong[4];var mask=new ulong[4];
        int w=rot==0?width:height,h=rot==0?height:width;
        int x0=Math.Min(2,w/8),y0=(int)(h*.19),y1=(int)(h*.83);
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
                int n=Math.Max(1,(r-l)*(b-t));
                int gray=(int)((sum[b,r]-sum[t,r]-sum[b,l]+sum[t,l]+n/2)/n);
                if(x>0){
                    int j=256-y*16-x;
                    if(gray>last)bits[j/64]|=1UL<<(j%64);
                    if(Math.Abs(gray-last)>=4){mask[j/64]|=1UL<<(j%64);count++;}
                }
                last=gray;
            }
        }
        return (bits,mask,count);
    }
}
