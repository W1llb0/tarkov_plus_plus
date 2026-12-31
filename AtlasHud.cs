using System.Drawing.Drawing2D;

sealed partial class AtlasWindow {
    Rectangle expanded;
    Point? hudPosition;
    int hudSize=300,lastShape=1;
    readonly ContextMenuStrip hudMenu=new(){ShowImageMargin=false,BackColor=Ink,ForeColor=Color.WhiteSmoke,RenderMode=ToolStripRenderMode.System};
    static GraphicsPath Outline(int shape,float w,float h,float pad){
        var path=new GraphicsPath();
        if(shape==1)path.AddEllipse(pad,pad,w-2*pad,h-2*pad);
        else{
            float cut=w*.06f,r=w-pad,b=h-pad,p=pad;
            path.AddPolygon(new PointF[]{new(p+cut,p),new(r-cut,p),new(r,p+cut),new(r,b-cut),new(r-cut,b),new(p+cut,b),new(p,b-cut),new(p,p+cut)});
        }
        return path;
    }
    void InitHud(){
        var strip=new Panel{Dock=DockStyle.Top,Height=40,BackColor=Color.FromArgb(18,24,24),Padding=new Padding(8,4,4,4)};
        var caption=new Label{Text="T+   /   Атлас",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Sand,Cursor=Cursors.SizeAll};
        Point grab=default;
        caption.MouseDown+=(_,e)=>grab=e.Location;
        caption.MouseMove+=(_,e)=>{if(e.Button==MouseButtons.Left)Location=new(Left+e.X-grab.X,Top+e.Y-grab.Y);};
        strip.Controls.Add(caption);
        void Add(string name,int width,Action run){
            var b=new Button{Dock=DockStyle.Right,Width=width,Text=name,FlatStyle=FlatStyle.Flat,BackColor=Ink,ForeColor=Color.WhiteSmoke,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderColor=Color.FromArgb(57,69,65);b.Click+=(_,_)=>run();
            strip.Controls.Add(b);
        }
        Add("×",34,Hide);
        Add("Метки",72,()=>hudMenu.Show(Cursor.Position));
        Add("□  Квадрат",102,()=>SetShape(2));
        Add("◯  Круг",88,()=>SetShape(1));
        Controls.Add(strip);
        details.SetToolTip(caption,"Перетащи за заголовок. Ctrl + Shift + H меняет вид.");
        plan.MoveHud=at=>Location=new(Cursor.Position.X-at.X,Cursor.Position.Y-at.Y);
        plan.Expand=()=>SetShape(0);
        plan.Menu=point=>hudMenu.Show(plan,point);
        plan.Pick=Choose;
        hudMenu.ForeColor=SystemColors.MenuText;hudMenu.BackColor=SystemColors.Menu;hudMenu.ShowImageMargin=true;
        hudMenu.Items.Add("Развернуть карту   ·   двойной щелчок",null,(_,_)=>SetShape(0));
        hudMenu.Items.Add("Круг",null,(_,_)=>SetShape(1));
        hudMenu.Items.Add("Квадрат",null,(_,_)=>SetShape(2));
        foreach(int size in new[]{240,300,380}){
            hudMenu.Items.Add("Мини-карта   "+size,null,(_,_)=>{hudSize=size;SetShape(plan.Shape==0?lastShape:plan.Shape);});
        }
        hudMenu.Items.Add(new ToolStripSeparator());
        void Layer(string title,string type){
            var item=new ToolStripMenuItem(title){CheckOnClick=true,Checked=true};
            item.CheckedChanged+=(_,_)=>{
                if(item.Checked)plan.Hidden.Remove(type);else plan.Hidden.Add(type);
                plan.Invalidate();
            };
            hudMenu.Items.Add(item);
        }
        Layer("Двери","lock");Layer("Выходы","exit");Layer("Переходы и БТР","route");Layer("Питание","power");Layer("Опасные точки","danger");
        var track=new ToolStripMenuItem("Записать путь");
        hudMenu.Opening+=(_,_)=>track.Text=plan.Tracks?.Recording==true?"Сохранить путь":"Записать путь";
        track.Click+=(_,_)=>{
            if(plan.Tracks is not {} t)return;
            if(t.Recording)help.Text=t.Finish()?"Путь сохранён на этом ПК":"Не удалось сохранить путь · нужно от двух точек";
            else{
                t.Begin();help.Text="Запись · снимки не реже 15 с и не дальше 7 м друг от друга";
            }
            plan.DisplayLevel();
        };
        hudMenu.Items.Add(track);
        hudMenu.Items.Add("Очистить пути локации",null,(_,_)=>{
            if(MessageBox.Show(this,"Удалить свои записанные пути этой локации?","Пути",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            if(plan.Tracks?.Clear()==true)_=plan.Rebuild();
        });
        hudMenu.Items.Add("Своя карта для авто…",null,(_,_)=>SelectChart());
        hudMenu.Items.Add("Вернуть обзорную карту",null,(_,_)=>{
            if(!File.Exists(CustomPath(plan.ChartKey)))return;
            if(MessageBox.Show(this,"Сбросить привязку для этой локации? Исходный файл сохранится.","Карта",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            try{File.Delete(CustomPath(plan.ChartKey));plan.ReloadChart();}catch(Exception e) when(e is IOException or UnauthorizedAccessException){help.Text="Ошибка сброса карты";}
        });
        hudMenu.Items.Add("Сменить прозрачность",null,(_,_)=>Opacity=Opacity>.95?.78:Opacity>.7?.58:1);
        hudMenu.Items.Add("Скрыть   ·   Ctrl + Shift + M",null,(_,_)=>Hide());
        Disposed+=(_,_)=>hudMenu.Dispose();
    }
    public void ToggleHud()=>SetShape(plan.Shape==0?lastShape:0);
    void SetShape(int shape){
        if(shape==0&&plan.Shape==0)return;
        var area=Screen.FromControl(this).WorkingArea;
        if(plan.Shape==0)expanded=Bounds;else hudPosition=Location;
        plan.Capture=false;
        SuspendLayout();
        matches.Hide();plan.Shape=shape;
        foreach(Control child in Controls)
            if(child!=plan&&child!=matches)child.Visible=shape==0&&(child!=raid||Route.Count>0)&&(child!=course||course.Text.Length>0);
        if(shape==0){
            Region=null;MinimumSize=LogicalToDeviceUnits(new Size(435,545));Bounds=expanded;
        }else{
            lastShape=shape;
            MinimumSize=Size.Empty;
            int side=LogicalToDeviceUnits(hudSize),foot=LogicalToDeviceUnits(plan.Stops.Count>1?75:52);
            Size=new(side,side+foot);
            Location=hudPosition??new Point(area.Right-side-18,area.Top+20);
            using var outline=Outline(shape,side,side,0);
            var mask=new Region(outline);
            mask.Union(new Rectangle(0,side+LogicalToDeviceUnits(3),side,foot-LogicalToDeviceUnits(3)));
            Region=mask;
            plan.CenterPlayer();
        }
        Location=new(Math.Clamp(Left,area.Left,Math.Max(area.Left,area.Right-Width)),Math.Clamp(Top,area.Top,Math.Max(area.Top,area.Bottom-Height)));
        ResumeLayout(true);plan.Invalidate();
    }
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        if(m.Msg==0x84&&plan?.Shape==0){
            var pt=PointToClient(Cursor.Position);
            if(pt.X>=Width-16&&pt.Y>=Height-16)m.Result=17;
        }
    }
    public void VerifyHud(Action<Form,string> snap){
        foreach(var c in Colors){
            double L(Color s){
                double Part(byte b)=>b<=10?b/3294.6:Math.Pow((b/255d+.055)/1.055,2.4);
                return .2126*Part(s.R)+.7152*Part(s.G)+.0722*Part(s.B);
            }
            if(c.A!=255||(L(c)+.05)/(L(Ink)+.05)<4.5)throw new Exception("Stop contrast "+c);
        }
        PointF[] triangle=[new(0,0),new(1,0),new(0,1)];
        using var sample=new Bitmap(24,24);
        using(var fill=Graphics.FromImage(sample))fill.Clear(Color.Red);
        using var aligned=Align(sample,triangle,triangle,sample.Size);
        if(aligned.GetPixel(10,10).R<200)throw new Exception("Map import");
        location.SelectedIndex=2;
        if(!plan.ShowShot(new RaidShot(-76,-100,.5f,-.86f),mapKey,DateTime.Now))throw new Exception("Woods");
        Choose(options.First(d=>d.Exit));
        Choose(options.First(d=>d.Type=="quest"));
        Choose(options.Last(d=>d.Exit));
        Choose(options.Last(d=>d.Exit));
        if(Route.Count!=3||Route.Select(s=>s.Slot).Distinct().Count()!=3)throw new Exception("Raid stops");
        foreach(int shape in new[]{1,2}){
            SetShape(shape);
            if(plan.Width!=Width||plan.Height!=Height||Region==null||Region.IsVisible(1,1))throw new Exception("Mini-map mask");
            snap(this,shape==1?"circle":"square");
        }
        schedule.Start(0,Seconds);ApplyAutoState();
        snap(this,"automatic");
        SetShape(0);
        snap(this,"automatic-controls");
        StopAuto("Проверка");
        location.SelectedIndex=7;
        Choose(options.First(d=>d.Type=="quest"&&d.Floor==2));
        Choose(options.First(d=>d.Type=="lock"&&d.Name.Contains("215")));
        plan.ShowShot(new RaidShot(-42,65,-.5f,-.86f,1),mapKey,DateTime.Now);
        snap(this,"doors");
        location.SelectedIndex=2;
        if(Route.Count!=3)throw new Exception("Lost stops");
        if(schedule.Running||plan.AutoSeconds!=0||!interval.Enabled)throw new Exception("Auto state");
        if(!search.Visible||!course.Visible)throw new Exception("Restore atlas");
    }
    sealed partial class PlanCanvas {
        public int Shape;
        public string Title="";
        public Action<Point>? MoveHud,Menu;
        public Action? Expand;
        public Action<Destination?>? Pick;
        public Destination[] Points=[];
        public HashSet<string> Hidden=new();
        readonly List<(RectangleF Rect,Destination Point)> hits=[];
        int MapHeight=>Shape==0?Height:Width;
        public void CenterPlayer(){if(shot is {} p)center=new(p.U,p.V);}
        bool Fits(RectangleF r){
            float m=Shape==0?0:LogicalToDeviceUnits(11);
            if(r.Left<m||r.Right>Width-m||r.Top<m||r.Bottom>MapHeight-m)return false;
            if(Shape!=1)return true;
            float radius=Width*.5f;
            float x=Math.Max(Math.Abs(r.Left-radius),Math.Abs(r.Right-radius));
            float y=Math.Max(Math.Abs(r.Top-radius),Math.Abs(r.Bottom-radius));
            return x*x+y*y<(radius-m)*(radius-m);
        }
        void PaintPoints(Graphics g,RectangleF rect,List<RectangleF> occupied){
            hits.Clear();
            float k=DeviceDpi/96f;
            using var dark=new SolidBrush(Color.FromArgb(233,12,22,22));
            using var brush=new SolidBrush(Color.White);
            using var pen=new Pen(Color.White,1.7f){LineJoin=LineJoin.Round};
            foreach(var d in Points.OrderBy(p=>p.Exit?0:p.Type=="danger"?2:1)){
                if(d.Floor!=Level||Hidden.Contains(d.Type)||Stops.Any(s=>s.Place==d)||d.Type=="lock"&&zoom<2)continue;
                float x=rect.X+d.U*rect.Width,y=rect.Y+d.V*rect.Height;
                RectangleF hit=new(x-9*k,y-9*k,18*k,18*k);
                if(!Fits(hit)||occupied.Any(o=>o.IntersectsWith(hit)))continue;
                Color color=d.Type switch{"exit"=>Color.FromArgb(139,241,177),"lock"=>Color.Plum,"danger"=>Color.Salmon,"route"=>Color.SkyBlue,_=>Color.Gold};
                pen.Color=brush.Color=color;
                var state=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(k,k);
                g.FillEllipse(dark,-8,-8,16,16);
                if(d.Exit){
                    g.DrawLines(pen,new Point[]{new(-1,-5),new(-5,-5),new(-5,5),new(-1,5)});
                    g.DrawLine(pen,-2,0,5,0);g.DrawLines(pen,new Point[]{new(1,-4),new(5,0),new(1,4)});
                }else if(d.Type=="lock"){
                    g.DrawArc(pen,-3,-6,6,8,180,180);g.FillRectangle(brush,-4,-2,8,7);
                }else if(d.Type=="danger"){
                    g.DrawPolygon(pen,new Point[]{new(0,-6),new(-6,4),new(6,4)});
                    g.DrawLine(pen,0,-2,0,0);g.FillEllipse(brush,-1,1,2,2);
                }else if(d.Type=="power"){
                    g.FillPolygon(brush,new Point[]{new(0,-6),new(-4,1),new(0,1),new(-2,6),new(5,-2),new(1,-2),new(3,-6)});
                }else{
                    for(int i=-4;i<=0;i+=4)g.DrawLines(pen,new Point[]{new(i,-4),new(i+4,0),new(i,4)});
                }
                g.Restore(state);occupied.Add(hit);hits.Add((hit,d));
                if(zoom<(Shape==0?1.6f:2.5f)||d.Type is "danger" or "lock")continue;
                var size=g.MeasureString(d.Name,Font);
                RectangleF name=new(x+9*k,y-size.Height/2-1,size.Width+6,size.Height+2);
                if(!Fits(name))name.X=x-9*k-name.Width;
                if(!Fits(name)||occupied.Any(o=>o.IntersectsWith(name)))continue;
                g.FillRectangle(dark,name);g.DrawString(d.Name,Font,brush,name.X+3,name.Y+1);
                occupied.Add(name);hits.Add((name,d));
            }
        }
        void PaintHud(Graphics g){
            float k=DeviceDpi/96f,mid=Width*.5f;
            using var outline=Outline(Shape,Width,MapHeight,5*k);
            using var rim=new Pen(Color.FromArgb(232,15,23,23),10*k);
            g.DrawPath(rim,outline);
            using var tick=new Pen(Color.FromArgb(170,200,192,165),k);
            g.DrawPath(tick,outline);
            var state=g.Save();g.TranslateTransform(mid,mid);
            for(int i=0;i<60;i++){
                tick.Color=i%15==0?Sand:Color.FromArgb(175,193,201,183);
                tick.Width=i%15==0?3*k:k;
                if(Shape==1){
                    g.DrawLine(tick,0,-mid+2*k,0,-mid+(i%5==0?10:5)*k);g.RotateTransform(6);
                }else{
                    float a=(i%15-7)*Width/17;
                    g.DrawLine(tick,a,-mid+2*k,a,-mid+(i%15==7?10:5)*k);
                    if(i%15==14)g.RotateTransform(90);
                }
            }
            g.Restore(state);
            int top=MapHeight+LogicalToDeviceUnits(3);
            using var dark=new SolidBrush(Color.FromArgb(15,23,24));
            g.FillRectangle(dark,0,top,Width,Height-top);
            using var accent=new SolidBrush(Stops.FirstOrDefault(s=>s.Place==goal)?.Tint??Color.Aquamarine);
            g.FillRectangle(accent,0,top,3*k,Height-top);
            using var bold=new Font("Segoe UI",9,FontStyle.Bold);
            var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
            void Row(string s,Color c,int y,int w,Font f)=>TextRenderer.DrawText(g,s,f,new Rectangle((int)(11*k),top+(int)(y*k),w,(int)(22*k)),c,flags);
            Row((Tracks?.Recording==true?"● ":"")+(Levels.Length>1?BuildingRoute.Label(Level,MapId)+" / ":"")+(AutoSeconds>0?$"Авто {AutoSeconds}с  /  ":"")+(goal?.Name??Title),accent.Color,1,Width-(int)(88*k),bold);
            string hint="Двойной щелчок — атлас";
            if(goal!=null&&Fix is {} fix)hint=Preview?"Просмотр · "+BuildingRoute.Label(Level,MapId):walk?.Hint??(goal.Bearing(fix)+"  "+goal.Vertical(fix));
            else if(shot is {} pos&&labels.Length>0&&map!=null){
                var near=labels.MinBy(l=>MathF.Pow((l.X-pos.U)*map.Width,2)+MathF.Pow((l.Y-pos.V)*map.Height,2));
                hint="Ориентир · "+near!.Name;
            }
            Row(hint,Color.WhiteSmoke,23,Width-(int)(18*k),Font);
            PaintRanges(g,top+LogicalToDeviceUnits(46),k);
            TextRenderer.DrawText(g,shot==null?"Нет точки":captured.ToString("HH:mm:ss"),Font,new Rectangle(Width-(int)(78*k),top,(int)(68*k),(int)(24*k)),Color.Silver,flags|TextFormatFlags.Right);
        }
    }
}
