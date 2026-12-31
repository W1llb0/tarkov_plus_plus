using System.Drawing.Drawing2D;

sealed partial class AtlasWindow {
    readonly TextBox search=new(){BorderStyle=BorderStyle.None,Dock=DockStyle.Fill,BackColor=Color.FromArgb(38,46,48),ForeColor=Color.White};
    readonly ListBox matches=new(){Visible=false,IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed,BorderStyle=BorderStyle.None,
        BackColor=Color.FromArgb(26,33,35),ForeColor=Color.White,TabStop=false};
    readonly Label course=new(){Dock=DockStyle.Bottom,Height=27,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Sand,Visible=false,BackColor=Color.FromArgb(38,32,24)};
    readonly ToolTip details=new();
    Destination[] options=[];
    int mode;
    bool editing;
    public void SetMode(int value){
        if(value==mode)return;
        mode=value;LoadOptions();
    }
    void LoadOptions(){
        options=Destination.For(mapKey,mode);
        plan.Points=options.Where(d=>d.Type!="quest").ToArray();
        search.Enabled=options.Any(d=>d.Type!="danger");
        search.PlaceholderText=search.Enabled?"Задание, дверь или выход…":"Нет координат целей для этой карты";
        search.Clear();matches.Hide();RestoreRoute();
    }
    void Choose(Destination? goal){
        editing=true;matches.Hide();
        search.Clear();
        if(goal!=null){
            if(!Route.Any(s=>s.Place==goal)){
                int slot=Array.FindIndex(Colors,c=>Route.All(s=>s.Tint!=c));
                if(slot<0){help.Text="В плане уже 6 целей · убери одну кнопкой ×";editing=false;return;}
                Route.Add(new Stop(goal,slot));
            }
            RefreshRoute(goal);
        }
        editing=false;
    }
    void Suggest(){
        if(editing||!search.Enabled)return;
        matches.BeginUpdate();
        matches.Items.Clear();
        foreach(var d in Destination.Find(options,search.Text,plan.Fix))matches.Items.Add(d);
        if(matches.Items.Count==0)matches.Items.Add("Совпадений нет · попробуй часть названия");
        matches.SelectedIndex=0;
        matches.EndUpdate();
        PositionList();
        matches.Show();matches.BringToFront();
    }
    void PositionList(){
        matches.ItemHeight=LogicalToDeviceUnits(43);
        int count=Math.Clamp(plan.Height/matches.ItemHeight,1,5);
        matches.SetBounds(plan.Left,plan.Top,plan.Width,Math.Min(count,matches.Items.Count)*matches.ItemHeight);
    }
    public void VerifySearch(){
        search.Text="карман";
        search.Text="выход";
        if(!matches.Visible||matches.Items.Count<2)throw new Exception("Exit search");
    }
    public void VerifyGoal(){
        AcceptGoal();
        if(!course.Visible||course.Text.Length==0)throw new Exception("Destination missing");
    }
    void AcceptGoal(){
        if(matches.SelectedItem is not Destination d)return;
        Choose(d);plan.Focus();
    }
    Control SearchBar(){
        var row=new Panel{Dock=DockStyle.Top,Height=36,BackColor=search.BackColor,Padding=new Padding(10,8,4,0)};
        var clear=new Button{Dock=DockStyle.Right,Width=38,Text="×",AccessibleName="Очистить поиск",FlatStyle=FlatStyle.Flat,ForeColor=Sand};
        clear.FlatAppearance.BorderSize=0;
        clear.Click+=(_,_)=>{Choose(null);plan.Focus();};
        var add=new Label{Dock=DockStyle.Left,Width=125,Text="+ Добавить цель",ForeColor=Sand,TextAlign=ContentAlignment.TopLeft,Cursor=Cursors.Hand};
        add.Click+=(_,_)=>{search.Focus();Suggest();};
        row.Controls.Add(search);row.Controls.Add(add);row.Controls.Add(clear);
        search.AccessibleName="Найти выход или задание";
        search.Enter+=(_,_)=>{search.SelectAll();Suggest();};
        search.Click+=(_,_)=>Suggest();
        search.TextChanged+=(_,_)=>{
            if(editing)return;

            Suggest();
        };
        search.KeyDown+=(_,e)=>{
            if(e.KeyCode is not (Keys.Up or Keys.Down or Keys.Enter or Keys.Escape))return;
            e.SuppressKeyPress=true;
            if(e.KeyCode==Keys.Escape){matches.Hide();plan.Focus();return;}
            if(!matches.Visible)Suggest();
            if(e.KeyCode==Keys.Enter)AcceptGoal();
            else matches.SelectedIndex=Math.Clamp(matches.SelectedIndex+(e.KeyCode==Keys.Up?-1:1),0,matches.Items.Count-1);
        };
        search.Leave+=(_,_)=>BeginInvoke(()=>{if(!matches.Focused&&!search.Focused)matches.Hide();});
        matches.Leave+=(_,_)=>matches.Hide();
        matches.MouseClick+=(_,e)=>{if(matches.IndexFromPoint(e.Location)>=0)AcceptGoal();};
        matches.DrawItem+=(_,e)=>{
            if(e.Index<0||e.Index>=matches.Items.Count)return;
            using var bg=new SolidBrush(e.Index==matches.SelectedIndex?Color.FromArgb(51,68,67):matches.BackColor);
            e.Graphics.FillRectangle(bg,e.Bounds);
            var r=e.Bounds;r.Inflate(-9,0);r.Height/=2;
            void Line(string text,Color color)=>TextRenderer.DrawText(e.Graphics,text,Font,r,color,
                TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
            if(matches.Items[e.Index] is not Destination d){Line(matches.Items[e.Index].ToString()!,Sand);return;}
            var dist=plan.Fix is {} f?$" · {d.Guide(f).Meters:0} м":"";
            Line(d.Kind+dist+d.Level+"   "+d.Name,d.Exit?Color.Aquamarine:Sand);
            r.Y+=r.Height;
            Line(d.Type=="lock"?ContextFor(d):d.Info,Color.Gainsboro);
        };
        plan.Resize+=(_,_)=>{if(matches.Visible)PositionList();};
        Deactivate+=(_,_)=>matches.Hide();
        plan.Course=text=>{
            raid.Invalidate();
            var d=plan.Active;
            var hint=d==null?"":ContextFor(d);
            course.Visible=plan.Shape==0&&text.Length>0;
            course.Height=LogicalToDeviceUnits(hint.Length==0?26:46);
            course.Text=text+(hint.Length==0?"":"\n"+hint);
            details.SetToolTip(course,course.Text);
        };
        return row;
    }
    sealed partial class PlanCanvas{
        Destination? goal;
        public RaidShot? Fix{get;private set;}
        public Action<string>? Course;
        public void SetGoal(Destination? value){
            goal=value;
            if(value!=null){
                target=-1;
                if(shot is {} s)center=new(s.U,s.V);
                else center=new(value.U,value.V);
            }
            UpdateCourse();Invalidate();
        }
        void UpdateCourse()=>_=Rebuild();
        void PaintStop(Graphics g,RectangleF rect,List<RectangleF> occupied,Stop stop){
            var goal=stop.Place;
            bool selected=goal==this.goal;
            float k=DeviceDpi/96f;
            PointF end=new(rect.X+goal.U*rect.Width,rect.Y+goal.V*rect.Height);
            float margin=(Shape==0?14:23)*k;
            if(Width<=2*margin||MapHeight<=2*margin)return;
            var edge=new RectangleF(margin,margin,Width-2*margin,MapHeight-2*margin);
            bool outside=!edge.Contains(end);
            PointF start=shot is {} s?new(rect.X+s.U*rect.Width,rect.Y+s.V*rect.Height):new(Width/2f,MapHeight/2f);
            var origin=edge.Contains(start)?start:new PointF(Width/2f,MapHeight/2f);
            float dx=end.X-origin.X,dy=end.Y-origin.Y;
            if(Shape==1){
                var mid=new PointF(Width/2f,MapHeight/2f);
                float radius=Width/2f-margin;
                outside=MathF.Pow(end.X-mid.X,2)+MathF.Pow(end.Y-mid.Y,2)>radius*radius;
                if(outside){
                    float angle=MathF.Atan2(end.Y-mid.Y,end.X-mid.X);
                    end=new(mid.X+radius*MathF.Cos(angle),mid.Y+radius*MathF.Sin(angle));
                    dx=end.X-mid.X;dy=end.Y-mid.Y;
                }
            }else if(outside){
                float scale=Math.Min(dx==0?float.PositiveInfinity:((dx>0?edge.Right:edge.Left)-origin.X)/dx,
                    dy==0?float.PositiveInfinity:((dy>0?edge.Bottom:edge.Top)-origin.Y)/dy);
                end=new(origin.X+scale*dx,origin.Y+scale*dy);
            }
            using var halo=new Pen(Color.FromArgb(195,17,18,16),5*k);
            using var path=new Pen(stop.Tint,2*k){DashPattern=[4,3]};
            if(shot!=null&&selected&&!Preview&&walk==null&&routeText!="Ищу проход…"){
                g.DrawLine(halo,start,end);g.DrawLine(path,start,end);
            }
            var anchor=end;
            for(int attempt=0;attempt<24&&occupied.Any(r=>r.Contains(end));attempt++){
                float angle=attempt*MathF.PI/4,offset=(attempt/8+1)*25*k;
                var next=new PointF(anchor.X+MathF.Cos(angle)*offset,anchor.Y+MathF.Sin(angle)*offset);
                if(Fits(new(next.X-11*k,next.Y-11*k,22*k,22*k)))end=next;
            }
            if(end!=anchor)g.DrawLine(path,anchor,end);
            var state=g.Save();
            g.TranslateTransform(end.X,end.Y);g.RotateTransform(MathF.Atan2(dy,dx)*180/MathF.PI);
            g.ScaleTransform(k,k);
            PointF[] shape=outside?[new(10,0),new(-8,-9),new(-5,0),new(-8,9)]:[new(0,-9),new(9,0),new(0,9),new(-9,0)];
            using var outline=new Pen(Color.FromArgb(22,22,18),4){LineJoin=LineJoin.Round};
            using var fill=new SolidBrush(stop.Tint);
            g.DrawPolygon(outline,shape);g.FillPolygon(fill,shape);

            g.Restore(state);
            if(goal.Floor!=Level){
                string arrow=goal.Floor>Level?"↑":"↓";
                TextRenderer.DrawText(g,arrow,Font,new Point((int)end.X+5,(int)end.Y-9),stop.Tint,Ink);
            }
            if(Stops.Count>1){
                g.FillEllipse(fill,end.X-8*k,end.Y-8*k,16*k,16*k);
                TextRenderer.DrawText(g,stop.Number,Font,new Rectangle((int)(end.X-9*k),(int)(end.Y-9*k),(int)(18*k),(int)(18*k)),
                    Color.Black,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
            }
            occupied.Add(new(end.X-margin,end.Y-margin,margin*2,margin*2));
        }
    }
}
