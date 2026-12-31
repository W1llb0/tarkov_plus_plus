using System.Drawing.Drawing2D;

sealed partial class AtlasWindow {
    static readonly Color[] Colors=[Color.FromArgb(255,185,112),Color.DeepSkyBlue,Color.HotPink,Color.Khaki,Color.MediumSpringGreen,Color.Plum];
    sealed record Stop(Destination Place,int Slot){
        public Color Tint=>Colors[Slot];
        public string Number=>(Slot+1).ToString();
        public string Range(RaidShot? fix)=>fix is {} f?$"{Place.Guide(f).Meters:0} м":"—";
    }
    readonly ListBox raid=new(){Dock=DockStyle.Bottom,Visible=false,IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed,
        BorderStyle=BorderStyle.None,ForeColor=Color.White,BackColor=Ink,AccessibleName="План рейда"};
    readonly Dictionary<(string,int),List<Stop>> routes=new();
    List<Stop> Route=>routes[(mapKey,mode)];
    void RestoreRoute(){
        if(!routes.TryGetValue((mapKey,mode),out var route))routes[(mapKey,mode)]=route=[];
        plan.Stops=route;
        RefreshRoute(route.FirstOrDefault()?.Place);
    }
    string ContextFor(Destination d){
        string line=d.Hint;
        if(d.Type=="quest"){
            var door=options.Where(p=>p.Type=="lock"&&p.Floor==d.Floor&&d.Height!=null&&p.Height!=null&&Math.Abs(d.Height.Value-p.Height.Value)<2.5)
                .Select(p=>(p,dist:Math.Sqrt(Math.Pow(p.X-d.X,2)+Math.Pow(p.Z-d.Z,2)))).OrderBy(v=>v.dist).FirstOrDefault();
            if(door.p!=null&&door.dist<=10)line+="  ·  Замок рядом (~"+Math.Round(door.dist)+" м)  "+door.p.Name;
        }
        return line.Trim(' ','·');
    }
    void RefreshRoute(Destination? active){
        raid.BeginUpdate();raid.Items.Clear();
        foreach(var stop in Route)raid.Items.Add(stop);
        raid.ItemHeight=LogicalToDeviceUnits(46);
        raid.Height=Math.Min(3,Route.Count)*raid.ItemHeight;
        raid.Visible=plan.Shape==0&&Route.Count>0;
        raid.SelectedIndex=Route.FindIndex(s=>s.Place==active);
        raid.EndUpdate();
        plan.SetGoal(active);
    }
    void InitRaid(){
        Controls.Add(raid);
        raid.DrawItem+=(_,e)=>{
            if(e.Index<0||e.Index>=raid.Items.Count)return;
            var s=(Stop)raid.Items[e.Index];var d=s.Place;
            var r=e.Bounds;
            bool active=s.Place==plan.Active;
            using var bg=new SolidBrush(active?Color.FromArgb(43,54,54):Ink);
            using var accent=new SolidBrush(s.Tint);
            e.Graphics.FillRectangle(bg,r);e.Graphics.FillRectangle(accent,0,r.Y,4,r.Height-1);
            int P(int n)=>LogicalToDeviceUnits(n);
            void TextAt(string line,int x,int y,int w,Color c)=>TextRenderer.DrawText(e.Graphics,line,Font,
                new Rectangle(x,r.Y+P(y),w,P(21)),c,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter);
            TextAt(s.Number,P(9),11,P(21),s.Tint);
            TextAt(d.Name,P(30),1,r.Width-P(220),s.Tint);
            TextAt(s.Range(plan.Fix),r.Width-P(186),1,P(72),s.Tint);
            TextAt(d.Vertical(plan.Fix),r.Width-P(114),1,P(83),ForeColor);
            TextAt(d.Type=="quest"?d.Info:ContextFor(d),P(30),22,r.Width-P(68),Color.LightGray);
            TextAt("×",r.Width-P(25),12,P(23),Color.White);
        };
        raid.MouseClick+=(_,e)=>{
            int i=raid.IndexFromPoint(e.Location);
            if(i<0||i>=Route.Count)return;
            var d=Route[i].Place;
            if(e.X>=raid.ClientSize.Width-LogicalToDeviceUnits(32)){
                Route.RemoveAt(i);
                RefreshRoute(plan.Active==d?Route.FirstOrDefault()?.Place:plan.Active);
            }else{plan.SetGoal(d);raid.Invalidate();}
        };
        raid.MouseMove+=(_,e)=>{
            var i=raid.IndexFromPoint(e.Location);
            if(i<0||i>=Route.Count)return;
            var d=Route[i].Place;
            string tip=d.Name+d.Level+"\n"+d.Info+"\n"+ContextFor(d)+"\nЩелчок — вести к цели. × — убрать.";
            if(details.GetToolTip(raid)!=tip)details.SetToolTip(raid,tip);
        };
    }
    sealed partial class PlanCanvas{
        public List<Stop> Stops=[];
        public Destination? Active=>goal;
        public void PaintCourse(Graphics g,RectangleF rect,List<RectangleF> occupied){
            foreach(var s in Stops.OrderByDescending(s=>s.Place==goal))PaintStop(g,rect,occupied,s);
        }
        void PaintRanges(Graphics g,int top,float k){
            if(Stops.Count<2)return;
            float w=(float)Width/Stops.Count;
            for(int i=0;i<Stops.Count;i++){
                var s=Stops[i];
                using var brush=new SolidBrush(s.Tint);
                g.FillRectangle(brush,i*w+2,top,w-4,2*k);
                var value=s.Range(Fix);
                if(w>75*k)value=s.Number+" · "+value;
                TextRenderer.DrawText(g,value,Font,new Rectangle((int)(i*w),top+2,(int)w,(int)(20*k)),s.Tint,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
            }
        }
    }
}
