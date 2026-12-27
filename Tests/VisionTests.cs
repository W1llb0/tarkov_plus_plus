static class VisionTests{
    public static void Run(Catalog data,string file){
        using var stream=File.OpenRead("Grid.bin");
        var vision=new Vision(data,stream);
        using var r=new BinaryReader(File.OpenRead(file));
        var scene=new byte[630,630];var truth=new Dictionary<(int,int),string>();
        bool stress=file.EndsWith(".scaled");
        int seen=0,correct=0,auto=0,wrong=0;
        var rng=new Random(122);
        while(r.BaseStream.Position<r.BaseStream.Length){
            var id=Convert.ToHexString(r.ReadBytes(12)).ToLowerInvariant();
            int w=r.ReadInt32(),h=r.ReadInt32();
            var pixels=r.ReadBytes(w*h);
            if(!data.ById.TryGetValue(id,out var i)||i.Width*63+1!=w||i.Height*63+1!=h)continue;
            int cols=i.Width,rows=i.Height;
            var grid=new byte[rows*63,cols*63];
            // Vary alignment, brightness and noise. Rotate every third non-square item.
            bool turn=seen%3==0&&cols!=rows;
            if(turn)grid=new byte[cols*63,rows*63];
            int ox=rng.Next(2),oy=rng.Next(2);
            for(int y=0;y<h-1;y++)for(int x=0;x<w-1;x++){
                var v=(byte)Math.Clamp(pixels[(y+oy)*w+x+ox]+rng.Next(-4,5)+7,0,255);
                if(turn)grid[x,h-2-y]=v;else grid[y,x]=v;
            }
            if(turn)(cols,rows)=(rows,cols);
            if(stress){
                int pitch=new[]{45,55,72,84,96}[seen%5];
                int xoff=rng.Next(-3,4),yoff=rng.Next(-3,4);
                var scaled=new byte[rows*pitch,cols*pitch];
                for(int y=0;y<rows*pitch;y++)for(int x=0;x<cols*pitch;x++){
                    int xx=(x-xoff)*63/pitch,yy=(y-yoff)*63/pitch;
                    var gray=xx<0||yy<0||xx>=cols*63||yy>=rows*63?25:grid[yy,xx];
                    scaled[y,x]=(byte)Math.Clamp((int)(gray*.82+16),0,255);
                }
                grid=scaled;
            }
            if(!stress&&cols==1&&rows==1&&truth.Count<90){
                int left=truth.Count%10,top=truth.Count/10;
                truth[(left,top)]=id;
                for(int y=0;y<63;y++)for(int x=0;x<63;x++)scene[top*63+y,left*63+x]=grid[y,x];
            }
            var results=vision.Match(grid,cols,rows,[]);
            seen++;
            if(results.Any(p=>p.Candidates[0].Id==id))correct++;
            foreach(var p in results.Where(p=>p.Confident)){auto++;if(p.Candidates[0].Id!=id)wrong++;}
        }
        if(!stress){
            var padded=new byte[638,641];
            for(int y=0;y<630;y++)for(int x=0;x<630;x++)
                padded[y+5,x+4]=x%63==0||y%63==0?(byte)92:scene[y,x];
            var offset=vision.Match(padded,10,10,[]);
            int good=offset.Count(p=>truth.GetValueOrDefault((p.X,p.Y))==p.Candidates[0].Id);
            Console.WriteLine($"Padded grid: {good} correct in 90, estimated {Vision.Estimate(padded)}");
            if(good<60||Vision.Estimate(padded)!=(10,10))throw new Exception("offset grid");
        }
        var picks=vision.Match(scene,10,10,[]);
        int bad=picks.Count(p=>p.Confident&&truth.GetValueOrDefault((p.X,p.Y))!=p.Candidates[0].Id);
        Console.WriteLine($"10x10 grid {picks.Count} proposals, {picks.Count(p=>p.Confident)} accepted, {bad} wrong, estimated grid {Vision.Estimate(scene)}");
        if(bad>1)throw new Exception("grid");
        Console.WriteLine($"Vision {seen} samples, {correct} top matches, {auto} accepted, {wrong} false positives");
        if(correct<seen*.5||wrong>Math.Max(auto*.03,1))throw new Exception("visual precision");
    }
}
