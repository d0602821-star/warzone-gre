using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class WarzoneSetup {
    readonly PingPlot plot = new PingPlot();
    static readonly Color Blue = Color.FromArgb(124,180,255);
    sealed class PingPlot : Control {
        sealed class Sample {
            public DateTime time;
            public double?[] values;
        }
        const int Capacity = 60;
        readonly List<Sample> points = new List<Sample>();
        readonly ToolTip hover = new ToolTip();
        string key = "";
        string[] names = {"A","B"};
        int cursor = -1;
        public int Count { get { return points.Count; } }
        public string Message = "Ожидание данных UDP";
        public PingPlot() {
            DoubleBuffered = true;
            BackColor = Paper;
            AccessibleName = "История медианной задержки UDP в миллисекундах";
        }
        public void Reset(string id) {
            key = id;
            points.Clear();
            HideCursor();
        }
        public void Append(string id, DateTime time, double? a, double? b, string first, string second) {
            if (id != key || (Count>0 && time<points[Count-1].time)) Reset(id);
            if (Count == Capacity) points.RemoveAt(0);
            names = new[]{first,second};
            points.Add(new Sample {time=time,values=new[]{a,b}});
            HideCursor();
        }
        public void Gap() {
            if(Count>0) Append(key,DateTime.Now,null,null,names[0],names[1]);
            Message="Нет связи. Ожидание следующего опроса…";
            Invalidate();
        }
        void HideCursor() {
            cursor = -1;
            hover.Hide(this);
            Invalidate();
        }
        protected override void Dispose(bool disposing) {
            if (disposing) hover.Dispose();
            base.Dispose(disposing);
        }
        float X(int i) {
            if (Count < 2) return Width - 44;
            double span = (points[Count-1].time-points[0].time).TotalSeconds;
            return 54 + (Width-98)*(float)(span>0 ? (points[i].time-points[0].time).TotalSeconds/span : (double)i/(Count-1));
        }
        protected override void OnMouseLeave(EventArgs e) { HideCursor(); }
        protected override void OnMouseMove(MouseEventArgs e) {
            if (Count==0) return;
            int k=0;
            for(int i=1;i<Count;i++) if(Math.Abs(X(i)-e.X)<Math.Abs(X(k)-e.X)) k=i;
            if(k==cursor) return;
            cursor=k;
            var p=points[k];
            string text=p.time.ToString("HH:mm:ss");
            for(int j=0;j<2;j++) text+="\n"+names[j]+"   "+(p.values[j].HasValue?p.values[j].Value+" мс":"нет данных");
            hover.Show(text,this,Math.Min(Width-160,e.X+10),12,10000);
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            double low=double.MaxValue,high=-1;
            foreach(var p in points) foreach(var v in p.values) if(v.HasValue) {
                low=Math.Min(low,v.Value); high=Math.Max(high,v.Value);
            }
            if(high<0) {
                TextRenderer.DrawText(g,Message,Font,ClientRectangle,Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                return;
            }
            low=Math.Max(0,Math.Floor((low-2)/5)*5);
            double step=Math.Max(6,Math.Ceiling((high+2-low)/4)*2);
            float bottom=Height-39;
            using(var grid=new Pen(Color.FromArgb(47,66,92))) {
                for(int i=0;i<5;i++) {
                    float y=bottom-i*(bottom-19)/4;
                    g.DrawLine(grid,54,y,Width-44,y);
                    TextRenderer.DrawText(g,(low+i*step/2).ToString(),Font,new Point(4,(int)y-8),Muted);
                }
                if(cursor>=0) g.DrawLine(Pens.SlateGray,X(cursor),8,X(cursor),bottom);
            }
            int stride=Math.Max(1,(Count-1+4)/5);
            for(int i=Count-1;i>=0;i-=stride)
                TextRenderer.DrawText(g,points[i].time.ToString("HH:mm:ss"),Font,new Point((int)X(i)-34,Height-29),Muted);
            for(int j=0;j<2;j++) using(var pen=new Pen(j==0?Teal:Blue,3.1f)) {
                if(j==1) pen.DashStyle=DashStyle.Dash;
                PointF? prev=null;
                for(int i=0;i<Count;i++) {
                    var v=points[i].values[j];
                    if(!v.HasValue) {prev=null;continue;}
                    var p=new PointF(X(i),bottom-(float)((v.Value-low)/(2*step))*(bottom-19));
                    if(prev.HasValue && (points[i].time-points[i-1].time).TotalSeconds<19) g.DrawLine(pen,prev.Value,p);
                    float r=i==cursor||i==Count-1?5:3;
                    g.FillEllipse(pen.Brush,p.X-r,p.Y-r,2*r,2*r);
                    prev=p;
                }
            }
        }
    }
}
