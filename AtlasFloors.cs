using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

sealed partial class AtlasWindow {
    readonly ComboBox floorChoice=Choice("Этаж карты");
    readonly Label floorNote=new(){Dock=DockStyle.Fill,ForeColor=Color.Aquamarine,TextAlign=ContentAlignment.MiddleLeft};
    bool loadingLevels;
    Control FloorBar(){
        var row=new Panel{Dock=DockStyle.Top,Height=33,Padding=new Padding(8,4,8,2),BackColor=Ink};
        floorChoice.Dock=DockStyle.Right;floorChoice.Width=157;
        var zoom=new Button{Text="Ближе",Dock=DockStyle.Right,Width=73,FlatStyle=FlatStyle.Flat,ForeColor=Sand};
        zoom.FlatAppearance.BorderSize=0;zoom.Click+=(_,_)=>plan.CloseUp();
        row.Controls.Add(floorNote);row.Controls.Add(zoom);row.Controls.Add(floorChoice);
        floorChoice.SelectedIndexChanged+=(_,_)=>{
            if(loadingLevels)return;
            plan.ViewLevel(floorChoice.SelectedIndex<=0?null:plan.Levels[floorChoice.SelectedIndex-1]);
        };
        plan.LevelStatus=t=>floorNote.Text=t;
        return row;
    }
    void LoadLevels(string key){
        loadingLevels=true;
        plan.OpenLevels(key);
        floorChoice.Items.Clear();floorChoice.Items.Add("Авто по высоте");
        foreach(int floor in plan.Levels)floorChoice.Items.Add(BuildingRoute.Label(floor,key));
        floorChoice.SelectedIndex=0;
        floorChoice.Enabled=plan.Levels.Length>1;
        loadingLevels=false;
    }
    public async Task VerifyFloors(Action<Form,string> snap){
        location.SelectedIndex=0;
        var room=options.First(p=>p.Type=="lock"&&p.Name.Contains("220"));
        Choose(room);
        plan.ShowShot(new RaidShot(room.X,room.Z-12,0,1,1.2f),mapKey,DateTime.Now);
        await plan.Rebuild();plan.CloseUp();
        var stair=plan.StairEnd();
        snap(this,"entrance");
        plan.ShowShot(new RaidShot(698-1070*stair.U,-307+544*stair.V,0,1,3.8f),mapKey,DateTime.Now);
        await plan.Rebuild();
        if(!floorNote.Text.Contains("2 этаж"))throw new Exception("Level did not change");
        snap(this,"landing");
    }
    sealed partial class PlanCanvas{
        public WalkPoint StairEnd()=>walk is {Transition:>0}?walk.Points[walk.Transition]:throw new Exception("Stairs missing");
        public PersonalTracks? Tracks;
        BuildingRoute? grid;
        Bitmap? plate;
        int? overrideLevel,painted;
        int detected;
        string routeText="";
        WalkPath? walk;
        CancellationTokenSource? computing;
        public Action<string>? LevelStatus;
        public int[] Levels=[0];
        int Level=>overrideLevel??detected;
        bool Preview=>overrideLevel!=null&&Level!=detected;
        public void CloseUp(){
            if(!Preview&&shot is {} pos)center=new(pos.U,pos.V);
            else if(goal!=null)center=new(goal.U,goal.V);
            zoom=Math.Min(80,Math.Max(zoom*1.5f,MapId=="factory"?6:24));Invalidate();
        }
        void ClearRouting(){
            computing?.Cancel();computing?.Dispose();computing=null;
            walk=null;routeText="";
        }
        public void OpenLevels(string key){
            ClearRouting();plate?.Dispose();plate=null;painted=null;
            Tracks?.Finish();
            Tracks=new PersonalTracks(key,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TarkovPlus","Tracks"));
            grid=BuildingRoute.Open(key);
            Levels=grid?.Levels??[-1,0,1];
            overrideLevel=null;detected=0;
            DisplayLevel();
        }
        public void ViewLevel(int? level){
            overrideLevel=level;
            DisplayLevel();Report();
        }
        public void DisplayLevel(){
            string name=Levels.Length>1?BuildingRoute.Label(Level,MapId):"Земля";
            LevelStatus?.Invoke((Tracks?.Recording==true?"● Запись  ":"")+(overrideLevel==null?"":"Просмотр · ")+name+(AutoSeconds>0?" · схема":""));
            Invalidate();
        }
        void ReadLevel(){
            detected=Fix?.FloorAt(MapId)??0;
            if(!Levels.Contains(detected))detected=0;
            DisplayLevel();
        }
        Bitmap? Layer(){
            if(AutoSeconds!=0)return null;
            if(painted==Level)return plate;
            plate?.Dispose();plate=null;painted=Level;
            if(MapId=="the-lab"){
                using var s=Asset(MapId+"_"+Level+".png");
                using var i=Image.FromStream(s);
                return plate=new Bitmap(i);
            }
            if(grid==null||Level==0&&MapId!="factory")return null;
            int index=Array.IndexOf(Levels,Level);
            if(index<0)return null;
            var bitmap=new Bitmap(grid.Width,grid.Height,PixelFormat.Format8bppIndexed);
            var palette=bitmap.Palette;
            palette.Entries[0]=Color.FromArgb(21,29,32);palette.Entries[1]=Color.FromArgb(64,84,86);
            palette.Entries[2]=Color.FromArgb(126,135,125);palette.Entries[3]=Color.FromArgb(242,176,77);palette.Entries[4]=Color.FromArgb(122,76,68);
            bitmap.Palette=palette;
            var data=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.WriteOnly,bitmap.PixelFormat);
            try{
                for(int y=0;y<bitmap.Height;y++)Marshal.Copy(grid.Cells[index],y*grid.Width,data.Scan0+y*data.Stride,grid.Width);
            }finally{bitmap.UnlockBits(data);}
            return plate=bitmap;
        }
        void Report(){
            string line=goal==null?"":Fix==null?"Для направления сделай снимок в EFT":
                Preview?"Просмотр этажа · вернись к «Авто по высоте»":routeText.Length>0?routeText:goal.Bearing(Fix.Value);
            Course?.Invoke(line);
        }
        public async Task Rebuild(){
            ClearRouting();ReadLevel();
            if(goal==null||shot is not {} start||Fix==null){Report();return;}
            var mesh=grid;
            if(AutoSeconds!=0||mesh==null){
                walk=Tracks?.Follow(new(start.U,start.V,detected,2),goal);
                routeText=walk?.Hint??goal.Bearing(Fix.Value);Report();return;
            }
            var cts=computing=new();
            var token=cts.Token;
            var destination=goal;
            int level=detected;
            routeText="Ищу проход…";Report();
            try{
                var result=await Task.Run(()=>mesh.Find(start.U,start.V,level,destination,token),token);
                if(token.IsCancellationRequested||IsDisposed)return;
                walk=result;
                routeText=result?.Hint??"Нет пути по схеме · "+destination.Bearing(Fix!.Value);
                Report();Invalidate();
            }catch(OperationCanceledException){}
        }
        void DrawWalk(Graphics g,RectangleF rect,List<RectangleF> occupied){
            if(walk==null||goal==null)return;
            var line=walk.Points;
            var tint=Stops.FirstOrDefault(s=>s.Place==goal)?.Tint??Sand;
            float k=DeviceDpi/96f;
            PointF At(WalkPoint p)=>new(rect.X+p.U*rect.Width,rect.Y+p.V*rect.Height);
            using var edge=new Pen(Color.FromArgb(215,9,18,19),6*k){LineJoin=LineJoin.Round};
            using var ink=new Pen(tint,3*k){LineJoin=LineJoin.Round};
            using var path=new GraphicsPath();
            for(int i=1;i<line.Length;i++){
                if(line[i-1].Floor!=Level||line[i].Floor!=Level){path.StartFigure();continue;}
                path.AddLine(At(line[i-1]),At(line[i]));
            }
            if(path.PointCount>0){g.DrawPath(edge,path);g.DrawPath(ink,path);}
            void Mark(int i,string title){
                var p=At(line[i]);if(!ClientRectangle.Contains(Point.Round(p)))return;
                using var fill=new SolidBrush(tint);
                g.FillEllipse(Brushes.Black,p.X-6*k,p.Y-6*k,12*k,12*k);
                g.FillEllipse(fill,p.X-4*k,p.Y-4*k,8*k,8*k);
                var sz=TextRenderer.MeasureText(title,Font);
                var box=new Rectangle((int)Math.Clamp(p.X-sz.Width/2,0,Math.Max(0,Width-sz.Width)),(int)p.Y-sz.Height-8,sz.Width,sz.Height);
                if(occupied.Any(r=>r.IntersectsWith(box)))box.Y=(int)p.Y+9;
                TextRenderer.DrawText(g,title,Font,box,Color.Black,tint,TextFormatFlags.HorizontalCenter);
                occupied.Add(box);
            }
            for(int i=1;i<line.Length;i++){
                var a=line[i-1];var b=line[i];
                if(a.Floor!=Level)continue;
                if(a.Floor!=b.Floor)Mark(i-1,(b.Floor>a.Floor?"↑ ":"↓ ")+BuildingRoute.Label(b.Floor,MapId));
                else if(a.Surface==1&&b.Surface==2&&MapId!="factory")Mark(i,"Вход");
            }
        }
    }
}
