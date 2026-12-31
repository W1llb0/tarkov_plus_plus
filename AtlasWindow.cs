using System.Drawing.Drawing2D;
using System.Text.Json;

// Standalone desktop reference window. All coordinates are on the selected plan.
sealed partial class AtlasWindow : Form {
    static readonly (string File,string Label)[] Locations=[
        ("customs","Таможня"),("factory","Завод"),("woods","Лес"),("reserve","Резерв"),
        ("interchange","Развязка"),("shoreline","Берег"),("lighthouse","Маяк"),
        ("streets","Улицы Таркова"),("ground-zero","Эпицентр"),("labs","Лаборатория"),("terminal","Терминал")
    ];
    readonly ComboBox location=new(){DropDownStyle=ComboBoxStyle.DropDownList};
    readonly ComboBox focus=new(){DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=310};
    readonly Label help=new(){Dock=DockStyle.Bottom,Height=27,TextAlign=ContentAlignment.MiddleCenter};
    readonly PlanCanvas plan=new(){Dock=DockStyle.Fill};
    readonly JsonDocument names;
    static Stream Asset(string name)=>typeof(AtlasWindow).Assembly.GetManifestResourceStream("Atlas."+name)
        ??throw new InvalidDataException(name);
    static readonly Color Ink=Color.FromArgb(21,25,26),Sand=Color.FromArgb(255,185,112);
    protected override bool ShowWithoutActivation=>true;
    public AtlasWindow(){
        Text="Tarkov++   /   Атлас   ·   Ctrl + Shift + M";
        TopMost=true;ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(540,720);MinimumSize=new Size(435,545);
        Font=new Font("Segoe UI",9);BackColor=Ink;ForeColor=Color.WhiteSmoke;
        StartPosition=FormStartPosition.Manual;
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        Location=new Point(area.Right-Width-18,area.Top+24);
        using(var stream=Asset("places.json"))names=JsonDocument.Parse(stream);
        var bar=new TableLayoutPanel{Dock=DockStyle.Top,Height=42,ColumnCount=5,RowCount=1,Padding=new Padding(4)};
        bar.ColumnStyles.Add(new(SizeType.Percent,42));bar.ColumnStyles.Add(new(SizeType.Percent,58));
        for(int i=0;i<3;i++)bar.ColumnStyles.Add(new(SizeType.Absolute,36));
        foreach(var box in new[]{location,focus}){
            box.Anchor=AnchorStyles.Left|AnchorStyles.Right;box.FlatStyle=FlatStyle.Flat;
            box.BackColor=Color.FromArgb(46,52,52);box.ForeColor=ForeColor;bar.Controls.Add(box);
        }
        location.AccessibleName="Локация";focus.AccessibleName="Перейти к ориентиру";
        void Tool(string text,string label,Action action){
            var b=new Button{Text=text,AccessibleName=label,FlatStyle=FlatStyle.Flat,ForeColor=Sand,Dock=DockStyle.Fill,Margin=new Padding(1)};
            b.FlatAppearance.BorderColor=Color.FromArgb(68,73,71);b.Click+=(_,_)=>action();bar.Controls.Add(b);
        }
        Tool("−","Отдалить",()=>plan.Zoom(.75f));Tool("+","Приблизить",()=>plan.Zoom(1.33f));
        Tool("◐","Прозрачность",()=>Opacity=Opacity>.95?.78:Opacity>.7?.58:1);
        Controls.Add(plan);InitRaid();Controls.Add(course);Controls.Add(FloorBar());Controls.Add(SearchBar());Controls.Add(NavigationBar());Controls.Add(AutoBar());Controls.Add(help);navigation.CheckedChanged+=NavigationChanged;Controls.Add(bar);Controls.Add(matches);InitHud();
        plan.Message=s=>help.Text=s;
        location.Items.AddRange(Locations.Select(m=>(object)m.Label).ToArray());
        location.SelectedIndexChanged+=(_,_)=>LoadPlan();
        focus.SelectedIndexChanged+=(_,_)=>{
            if(focus.SelectedIndex==0)plan.ResetView();
            if(focus.SelectedIndex>0)plan.Go(focus.SelectedIndex-1);
        };
        location.SelectedIndex=0;
        KeyPreview=true;
        KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Escape){if(matches.Visible){matches.Hide();plan.Focus();}else Hide();e.Handled=true;}};
        FormClosing+=(_,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
        Shown+=(_,_)=>{
            var r=Screen.FromPoint(Cursor.Position).WorkingArea;
            Location=new Point(Math.Max(r.Left,r.Right-Width-16),r.Top+16);
        };
    }
    void LoadPlan(){
        StopAuto("Локация изменена");
        var id=Locations[location.SelectedIndex].File;
        var key=id switch{"streets"=>"streets-of-tarkov","labs"=>"the-lab",_=>id};
        plan.Title=Locations[location.SelectedIndex].Label;mapKey=key;sequence++;
        var labels=names.RootElement.GetProperty(key).EnumerateArray().Select(p=>
            new Landmark(p[0].GetSingle()/100000,p[1].GetSingle()/100000,p[3].GetString()!,p[5].GetInt32(),p[2].GetInt32())).ToArray();
        using var stream=Asset(id+".png");
        using var image=Image.FromStream(stream);
        plan.LoadImage(new Bitmap(image),labels);
        focus.Items.Clear();focus.Items.Add("Вся карта");
        foreach(var p in labels)focus.Items.Add(p.Name+(p.Floor==0?"":p.Floor<0?" · подвал":" · эт. "+p.Floor));
        focus.SelectedIndex=0;
        plan.MapId=key;LoadLevels(key);LoadOptions();
    }
    public void Verify(){
        for(int i=0;i<Locations.Length;i++){
            location.SelectedIndex=i;
            if(plan.FieldSize().Width<=0)throw new Exception("Field map missing");
            if(focus.Items.Count<2)throw new InvalidDataException("Нет ориентиров");
            focus.SelectedIndex=1;plan.Zoom(1.2f);
        }
        location.SelectedIndex=0;
        if(!plan.ShowShot(new RaidShot(163,-35,-1,-1),mapKey,DateTime.Now))throw new Exception("Atlas projection");
    }
    protected override void Dispose(bool disposing){if(disposing){pulse.Dispose();StopWatching();details.Dispose();names.Dispose();}base.Dispose(disposing);}
    record Landmark(float X,float Y,string Name,int Rank,int Floor);
    sealed partial class PlanCanvas:Control{
        Bitmap? map;
        Landmark[] labels=[];
        PointF center=new(.5f,.5f);
        PointF? pin;
        (float U,float V,float DU,float DV)? shot;
        DateTime captured;
        public void ClearShot(){shot=null;Fix=null;UpdateCourse();RefreshNote();}
        public bool ShowShot(RaidShot fix,string key,DateTime time){
            shot=fix.Project(key);
            if(shot is not {} p)return false;
            Fix=fix;UpdateCourse();captured=time;target=-1;center=new(p.U,p.V);zoom=Math.Max(zoom,3);
            if(Tracks?.Append(new(p.U,p.V,detected,2),Environment.TickCount64)==false){
                Tracks.Finish();DisplayLevel();
            }
            RefreshNote();return true;
        }
        Point? drag;
        float zoom=1;
        int target=-1;
        public Action<string>? Message;
        public PlanCanvas(){
            DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(13,18,21);
            Cursor=Cursors.Hand;TabStop=true;
        }
        public void LoadImage(Bitmap image,Landmark[] points){
            field?.Dispose();field=null;map?.Dispose();map=image;labels=points;shot=null;Fix=null;pin=null;ResetView();
        }
        public void ResetView(){center=new(.5f,.5f);target=-1;zoom=1;RefreshNote();}
        public void Go(int index){
            var p=labels[index];center=new(p.X,p.Y);target=index;zoom=4;RefreshNote();
        }
        void RefreshNote(){
            Message?.Invoke(shot!=null?$"Позиция на {captured:HH:mm:ss}   ·   Новый снимок EFT обновит метку":pin.HasValue?"Ручная метка   ·   ПКМ заменить   ·   двойной щелчок убрать":"Колесо — масштаб   ·   ЛКМ — сдвиг   ·   ПКМ — моя метка");
            Invalidate();
        }
        RectangleF BoundsOfMap(){
            if(map==null)return RectangleF.Empty;
            float unit=Math.Min((float)Width/map.Width,(float)MapHeight/map.Height)*zoom;
            float w=map.Width*unit,h=map.Height*unit;
            return new(Width*.5f-center.X*w,MapHeight*.5f-center.Y*h,w,h);
        }
        PointF Relative(Point point){
            var r=BoundsOfMap();return new((point.X-r.X)/r.Width,(point.Y-r.Y)/r.Height);
        }
        void MoveCenter(float x,float y){center=new(Math.Clamp(x,0,1),Math.Clamp(y,0,1));Invalidate();}
        public void Zoom(float factor,Point? point=null){
            if(Width==0||Height==0)return;
            if(Shape!=0){zoom=Math.Clamp(zoom*factor,1,80);Invalidate();return;}
            var at=point??new Point(Width/2,Height/2);
            var p=Relative(at);zoom=Math.Clamp(zoom*factor,1,80);
            if(zoom==1){ResetView();return;}
            var q=Relative(at);MoveCenter(center.X+p.X-q.X,center.Y+p.Y-q.Y);
        }
        protected override void OnMouseWheel(MouseEventArgs e)=>Zoom(MathF.Pow(1.25f,e.Delta/120f),e.Location);
        protected override void OnMouseDown(MouseEventArgs e){
            if(Shape!=0){
                if(e.Button==MouseButtons.Left){drag=e.Location;Capture=true;}
                if(e.Button==MouseButtons.Right)Menu?.Invoke(e.Location);
                return;
            }
            Focus();
            if(e.Button==MouseButtons.Right&&BoundsOfMap().Contains(e.Location)){pin=Relative(e.Location);RefreshNote();}
            if(e.Button==MouseButtons.Left){
                foreach(var h in hits)if(h.Rect.Contains(e.Location)&&h.Point.Type!="danger"){Pick?.Invoke(h.Point);return;}
                drag=e.Location;Capture=true;
            }
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e){if(Shape!=0){Expand?.Invoke();return;}pin=null;RefreshNote();}
        protected override void OnMouseMove(MouseEventArgs e){
            if(drag is not Point a||!Capture){
                if(Shape==0)foreach(var h in hits)if(h.Rect.Contains(e.Location)){
                    Message?.Invoke(h.Point.Kind+" · "+h.Point.Name+h.Point.Level+(h.Point.Exit?" · "+h.Point.Info:""));break;
                }
                return;
            }
            if(Shape!=0){MoveHud?.Invoke(a);return;}
            var r=BoundsOfMap();MoveCenter(center.X+(a.X-e.X)/r.Width,center.Y+(a.Y-e.Y)/r.Height);drag=e.Location;
        }
        protected override void OnMouseCaptureChanged(EventArgs e){drag=null;}
        protected override void OnMouseUp(MouseEventArgs e){Capture=false;drag=null;}
        protected override void OnPaint(PaintEventArgs e){
            if(map==null)return;
            var g=e.Graphics;var rect=BoundsOfMap();
            g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBilinear;
            var stateMap=g.Save();
            if(Shape!=0){using var mask=Outline(Shape,Width,MapHeight,0);g.SetClip(mask);}
            var image=AutoSeconds>0?Field():Layer()??map;
            var clip=RectangleF.Intersect(rect,new RectangleF(0,0,Width,MapHeight));
            if(!clip.IsEmpty)g.DrawImage(image,clip,new RectangleF((clip.X-rect.X)*image.Width/rect.Width,(clip.Y-rect.Y)*image.Height/rect.Height,clip.Width*image.Width/rect.Width,clip.Height*image.Height/rect.Height),GraphicsUnit.Pixel);
            PointF ScreenAt(float x,float y)=>new(rect.X+x*rect.Width,rect.Y+y*rect.Height);
            using var shade=new SolidBrush(Color.FromArgb(222,14,20,21));
            using var amber=new SolidBrush(Sand);
            using var text=new SolidBrush(Color.WhiteSmoke);
            var occupied=new List<RectangleF>();
            if(shot is {} player){
                var at=ScreenAt(player.U,player.V);
                occupied.Add(new(at.X-20,at.Y-20,40,40));
            }
            DrawWalk(g,rect,occupied);
            PaintCourse(g,rect,occupied);
            PaintPoints(g,rect,occupied);
            foreach(int i in Enumerable.Range(0,labels.Length).OrderBy(i=>i==target?0:1)){
                var label=labels[i];
                if(label.Floor!=Level&&i!=target)continue;
                if(i!=target&&zoom<(label.Rank switch{2=>1.7f,3=>3f,_=>1f}))continue;
                var pos=ScreenAt(label.X,label.Y);
                if(!ClientRectangle.Contains(Point.Round(pos)))continue;
                var name=label.Name;
                var size=g.MeasureString(name,Font);
                var r=new RectangleF(Math.Clamp(pos.X-size.Width/2,0,Math.Max(0,Width-size.Width-8)),Math.Clamp(pos.Y-size.Height-12,0,Math.Max(0,Height-size.Height-4)),size.Width+8,size.Height+4);
                if(!Fits(r)||occupied.Any(other=>r.IntersectsWith(other)))continue;
                occupied.Add(r);g.FillRectangle(shade,r);
                g.DrawString(name,Font,i==target||label.Rank==0?amber:text,r.X+4,r.Y+2);
                g.FillEllipse(amber,pos.X-2.5f,pos.Y-2.5f,5,5);
            }
            if(!Preview&&shot is {} fix){
                var pos=ScreenAt(fix.U,fix.V);
                var state=g.Save();
                g.TranslateTransform(pos.X,pos.Y);
                g.RotateTransform(MathF.Atan2(fix.DV*rect.Height,fix.DU*rect.Width)*180/MathF.PI);
                float unit=DeviceDpi/96f;g.ScaleTransform(unit,unit);
                using var cone=new LinearGradientBrush(new Point(0,0),new Point(76,0),Color.FromArgb(155,57,255,194),Color.FromArgb(0,57,255,194));
                g.FillPie(cone,-76,-76,152,152,-29,58);
                PointF[] arrow=[new(15,0),new(-10,-10),new(-6,0),new(-10,10)];
                using var edge=new Pen(Color.FromArgb(9,24,24),5){LineJoin=LineJoin.Round};
                g.DrawPolygon(edge,arrow);g.FillPolygon(Brushes.Aquamarine,arrow);
                g.DrawPolygon(Pens.White,arrow);g.Restore(state);
                occupied.Add(new RectangleF(pos.X-20*unit,pos.Y-20*unit,40*unit,40*unit));
            }
            if(pin is PointF mark){
                var p=ScreenAt(mark.X,mark.Y);
                using var ring=new Pen(Color.White,2);
                g.FillEllipse(Brushes.DeepSkyBlue,p.X-7,p.Y-7,14,14);
                g.DrawEllipse(ring,p.X-7,p.Y-7,14,14);
            }
            g.Restore(stateMap);if(Shape!=0)PaintHud(g);
        }
        protected override void Dispose(bool disposing){if(disposing){Tracks?.Finish();ClearRouting();plate?.Dispose();map?.Dispose();field?.Dispose();}base.Dispose(disposing);}
    }
}
