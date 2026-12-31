using System;
using System.Windows;
using System.Windows.Media;

namespace VidMK {
    internal enum Look { Tide, Forge, Phosphor, Rouge, Orbit, Aqua, Press, Plan, Candy, Pine }

    // Original design tokens. All drawing is native WPF; no browser or external theme files.
    internal sealed class Skin : System.ComponentModel.INotifyPropertyChanged {
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        internal void Translate() {
            var changed=PropertyChanged;
            if(changed!=null) changed(this,new System.ComponentModel.PropertyChangedEventArgs(String.Empty));
        }
        public readonly Look Id;
        public readonly string Name,Font;
        public readonly int Radius;
        public readonly SolidColorBrush Back,Surface,Well,Ink,Sub,Accent,Contrast,Hair;
        public SolidColorBrush Tone { get { return Id==Look.Press ? Ink : Accent; } }
        public SolidColorBrush Swatch { get { return Accent; } }
        public string Label { get { return L.T((int)Id<5 ? "深色" : "浅色")+" · "+ShortName; } }
        public string ShortName {get{return L.T(Name);}}
        public static SolidColorBrush Paint(string hex) {
            var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));
            brush.Freeze();
            return brush;
        }
        public static SolidColorBrush Alpha(SolidColorBrush source,double amount) {
            var c=source.Color;
            c.A=(byte)Math.Round(255*Math.Min(1,Math.Max(0,amount)));
            var result=new SolidColorBrush(c);
            result.Freeze(); return result;
        }
        static SolidColorBrush Mix(Color a,Color b,double weight) {
            var brush=new SolidColorBrush(Color.FromRgb((byte)Math.Round(a.R*weight+b.R*(1-weight)),
                (byte)Math.Round(a.G*weight+b.G*(1-weight)),(byte)Math.Round(a.B*weight+b.B*(1-weight))));
            brush.Freeze();return brush;
        }
        Skin(Look id,string name,string font,int radius,string colors) {
            Id=id; Name=name; Font=font; Radius=radius;
            var codes=colors.Split(' ');
            Back=Paint(codes[0]); Well=Paint(codes[1]); Ink=Paint(codes[2]);
            Accent=Paint(codes[3]); Contrast=Paint(codes[4]); Surface=Paint(codes[5]);
            Sub=Mix(Ink.Color,Back.Color,.78);
            Hair=Alpha(Ink,.16);
        }
        public static readonly Skin[] All={
            new Skin(Look.Tide,"潮汐","Segoe UI",13,"09182E 142B49 EDF5FF 69A5FF 081729 112743"),
            new Skin(Look.Forge,"铸造","Consolas",3,"1C1916 322B22 FCF0DB FFAD34 211B14 302A24"),
            new Skin(Look.Phosphor,"磷光","Consolas",1,"07150D 10291A D5FFE1 62FA98 062813 081B11"),
            new Skin(Look.Rouge,"赤幕","Georgia",2,"310F11 501B1D FFE8DD FF8781 3B0F11 4B1B1C"),
            new Skin(Look.Orbit,"星轨","Segoe UI",24,"180E25 311D45 F9ECFF DF93FF 250836 281835"),
            new Skin(Look.Aqua,"水镜","Segoe UI",19,"E0F7F7 F8FFFF 103E40 067E7D FFFFFF F1FFFF"),
            new Skin(Look.Press,"醒目","Arial Black",0,"F8F8EC EBEDD9 191E0B C9EF25 161B06 F8F8EC"),
            new Skin(Look.Plan,"构造","Consolas",3,"F3F3FF E6E5FE 272051 4B36BE FFFFFF F8F8FF"),
            new Skin(Look.Candy,"软糖","Segoe UI",18,"FFF0F8 FFFAFD 52213E CE247E FFFFFF FFFAFD"),
            new Skin(Look.Pine,"松间","Georgia",7,"F3F6ED E6EDDE 253D22 44773B FFFFFF F7FAF1")
        };
        // Project both far corners onto the design's gradient line. A simple WPF
        // angle uses a unit vector and ends too early on wide, shallow surfaces.
        public static LinearGradientBrush Linear(string a,string b,double angle,double aspect=1,string middle=null) {
            double dx=Math.Cos(angle*Math.PI/180)*aspect,dy=Math.Sin(angle*Math.PI/180);
            double factor=(Math.Abs(dx)+Math.Abs(dy))/(dx*dx+dy*dy);
            var brush=new LinearGradientBrush(Paint(a).Color,Paint(b).Color,
                new Point(.5-dx*factor/2,.5-dy*factor/2),new Point(.5+dx*factor/2,.5+dy*factor/2));
            if(middle!=null) brush.GradientStops.Add(new GradientStop(Paint(middle).Color,.57));
            brush.Freeze(); return brush;
        }
        public static RadialGradientBrush Glow(string hex,double x,double y,double rx,double ry) {
            var color=Paint(hex);
            var brush=new RadialGradientBrush(color.Color,Alpha(color,0).Color){
                Center=new Point(x,y),GradientOrigin=new Point(x,y),RadiusX=rx,RadiusY=ry};
            brush.Freeze();
            return brush;
        }
        public static DrawingBrush Tile(double width,double height,Action<DrawingContext> draw) {
            var tile=new DrawingGroup();
            using(var dc=tile.Open()) {
                var box=new Rect(0,0,width,height);
                dc.DrawRectangle(Brushes.Transparent,null,box);
                dc.PushClip(new RectangleGeometry(box));
                draw(dc);
                dc.Pop();
            }
            var b=new DrawingBrush(tile) { TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,
                ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,width,height),Viewport=new Rect(0,0,width,height) };
            b.Freeze(); return b;
        }
        public Brush Background(double width,double height) {
            var bg=new DrawingGroup();
            var box=new Rect(0,0,width,height);
            using(var dc=bg.Open()) {
                Action<Brush> fill=b=>dc.DrawRectangle(b,null,box);
                fill(Back);
                switch(Id) {
                    case Look.Tide: fill(Glow("163971",.38,-.3,.596,1.25)); break;
                    case Look.Forge:
                        fill(Tile(4,4,g=>g.DrawRectangle(Paint("03FFFFFF"),null,new Rect(0,3,4,1))));
                        break;
                    case Look.Phosphor: fill(Linear("08190E","040F09",0)); break;
                    case Look.Rouge: fill(Glow("5D2023",.5,0,.495,.99));break;
                    case Look.Orbit:
                        fill(Glow("421B57",.92,.44,.677,.412));
                        fill(Glow("4B2460",.1,.3,.56,.436));
                        // Preserve the 960×600 star field's proportions when the window changes size.
                        var star=Paint("5CFBDCFF");
                        double scale=width/960;
                        for(int n=0;n<100;n++) {
                            double radius=(n%4*.36+.26)*scale;
                            dc.DrawEllipse(star,null,new Point((n*239%957)*scale,(n*n*29%587)*scale),radius,radius);
                        }
                        break;
                    case Look.Aqua:
                        fill(Linear("DDF8F9","ECFCFC",42,width/height,"B9EBEB"));fill(Glow("FFFFFF",0,0,.735,.735));break;
                    case Look.Plan:
                        fill(Tile(17,17,g=>{
                            var grid=Paint("0D5341C8");
                            g.DrawRectangle(grid,null,new Rect(0,0,1,17));
                            g.DrawRectangle(grid,null,new Rect(0,0,17,1));
                        }));break;
                    case Look.Candy: fill(Tile(14,14,g=>g.DrawEllipse(Paint("33DC559A"),null,new Point(7,7),1.12,1.12)));break;
                    case Look.Pine: fill(Linear("FDFDF6","EEF4E9",30,width/height)); break;
                }
            }
            var brush=new DrawingBrush(bg){Viewbox=box,ViewboxUnits=BrushMappingMode.Absolute};
            brush.Freeze();return brush;
        }
        public Brush Glyph() {
            var g=new DrawingGroup();
            using(var dc=g.Open()) {
                dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,36,30));
                switch(Id) {
                    case Look.Tide: case Look.Aqua:
                        dc.DrawGeometry(Accent,null,Geometry.Parse("M0 5h7l9 17L25 5h8L19 30h-6z"));
                        dc.DrawGeometry(Alpha(Accent,.68),null,Geometry.Parse("M12 5h9l-4.5 9z M25 29l7-13h4v13z"));
                        break;
                    case Look.Orbit:
                        dc.DrawGeometry(Ink,null,Geometry.Parse("M18 4 Q19 14 30 15 Q19 16 18 26 Q16 16 6 15 Q16 14 18 4Z"));break;
                    case Look.Plan:
                        dc.DrawGeometry(null,new Pen(Accent,2),Geometry.Parse("M18 1L31 8V22L18 29L5 22V8ZM5 8L18 15L31 8M18 15V29"));break;
                    case Look.Candy:
                        for(int n=0;n<5;n++) {
                            double a=Math.PI*(n*.4-.5);
                            dc.DrawEllipse(Accent,null,new Point(18+9*Math.Cos(a),15+9*Math.Sin(a)),6.6,6.6);
                        }
                        dc.DrawEllipse(Back,null,new Point(18,15),4.3,4.3);break;
                    case Look.Pine:
                        dc.DrawGeometry(null,new Pen(Accent,2.5){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},
                            Geometry.Parse("M6,21 C2,5 19,7 29,2 C32,17 24,26 10,22 M5 27L22 12"));break;
                }
            }
            var icon=new DrawingBrush(g){Stretch=Stretch.Uniform};
            icon.Freeze();return icon;
        }
        public Brush Jewel() {
            var group=new DrawingGroup();
            using(var dc=group.Open()) {
                dc.DrawRectangle(Paint("49191B"),null,new Rect(0,0,62,19));
                dc.DrawGeometry(null,new Pen(Accent,1),Geometry.Parse("M16 9.5L19 7L22 9.5L19 12Z M40 9.5L43 7L46 9.5L43 12Z"));
                dc.DrawGeometry(Accent,null,Geometry.Parse("M27 9.5L31 6.5L35 9.5L31 12.5Z"));
            }
            var brush=new DrawingBrush(group);brush.Freeze();return brush;
        }
        public Brush Flourish() {
            var brush=new LinearGradientBrush(Alpha(Accent,0).Color,Alpha(Accent,0).Color,0);
            brush.GradientStops.Add(new GradientStop(Accent.Color,.5));brush.Freeze();return brush;
        }
    }
}
