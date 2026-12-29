using System;
using System.Windows;
using System.Windows.Media;

namespace Daymark
{
    internal static class City
    {
        static Color C(string hex) { return (Color)ColorConverter.ConvertFromString("#"+hex); }
        static Brush B(string hex) { return new SolidColorBrush(C(hex)); }
        static Brush Fade(string a,string b) { return new LinearGradientBrush(C(a),C(b),90); }
        static void Shape(DrawingContext d,Brush b,string path) { d.DrawGeometry(b,null,Geometry.Parse(path)); }
        static void Dot(DrawingContext d,Brush b,double x,double y,double r)
        {
            d.DrawEllipse(b,null,new Point(x,y),r,r);
        }
        static Brush Glow(string hex)
        {
            Color center=C(hex), edge=center;
            edge.A=0;
            return new RadialGradientBrush(center,edge);
        }

        static void Sky(DrawingContext d,bool night)
        {
            var sky=new LinearGradientBrush(C(night?"211E42":"E3D2EA"),C(night?"D77882":"FFB57C"),90);
            sky.GradientStops.Add(new GradientStop(C(night?"51417A":"FFCBC2"),.53));
            sky.GradientStops.Add(new GradientStop(C(night?"986098":"FFDBA4"),.82));
            d.DrawRectangle(sky,null,new Rect(0,0,408,150));
            var veil=new LinearGradientBrush(C(night?"2B213D":"FFF0E6"),C(night?"002B213D":"00FFF0E6"),0);
            veil.GradientStops.Add(new GradientStop(C(night?"F431243E":"E9FEEBED"),.53));
            d.DrawRectangle(veil,null,new Rect(0,0,298,150));
            if(night)
            {
                var random=new Random(708);
                Brush star=B("CEFFF4DF");
                for(int i=0;i<37;i++)
                {
                    double x=218+random.NextDouble()*189, y=43+random.NextDouble()*65;
                    if(Math.Abs(280-x)>21 || Math.Abs(74-y)>21) Dot(d,star,x,y,.32+random.NextDouble()*.48);
                }
                Shape(d,B("FFF4D8"),"M243,58 l.75,3 2.25,.5 -2.25,.65 -.75,3 -.75,-3 -2.25,-.65 2.25,-.5 Z M322,45 l.8,3.6 2.7,.7 -2.7,.6 -.8,3.6 -.8,-3.6 -2.7,-.6 2.7,-.7 Z");
                Dot(d,Glow("7DFFDEB6"),280,74,45);
                Dot(d,Fade("FFF8E6","FFD2AA"),280,74,15);
                Shape(d,B("2AC6888A"),"M268,73 Q269,82 281,84 L284,89 Q267,89 265,74 Z");
                Dot(d,B("28CB8588"),288,68,2.2);
                Dot(d,B("28CB8588"),284,65,1.1);
            }
            else
            {
                Dot(d,Glow("D3FFA352"),282,89,75);
                Dot(d,B("50FFDC96"),282,89,29);
                Dot(d,Fade("FFF5B1","FF9959"),282,89,23);
                var bird=new Pen(B("936077"),1.1){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
                d.DrawGeometry(null,bird,Geometry.Parse("M227,77 q4,-1 7,3 q1,-4 6,-5 M245,61 q3,-1 5,2 q1,-3 5,-4 M242,70 q2,-1 4,1 q1,-2 3,-2"));
            }
            Shape(d,B(night?"45EDA1B1":"A0FFF6D9"),
                "M214,101 Q227,100 233,98 Q242,95 250,98 Q255,97 261,100 L293,101 Z "+
                "M306,63 L340,61 Q347,56 358,59 Q364,60 369,58 Q383,54 393,57 L408,56 V60 Z");
            Shape(d,B(night?"3AFCACAF":"80FFEFCD"),"M269,93 L298,91 Q305,88 312,91 L343,92 Z M221,106 H248 L238,107 Z");
        }

        static void Skyline(DrawingContext d,bool night)
        {
            // The distant roofs are low in the middle to leave a band of sunset over the water.
            Shape(d,Fade(night?"995B84":"ECA092",night?"BD758A":"FFC189"),
                "M193,150 L222,124 241,121 250,113 262,121 278,114 290,116 318,99 339,108 377,95 408,93 V150 Z");
            var random=new Random(416);
            Brush distant=Fade(night?"684675":"CD808C",night?"8B587F":"F1A086");
            for(int x=212;x<408;)
            {
                int w=random.Next(4,12), top=random.Next(110,130);
                if(x<227) top+=13;
                d.DrawRectangle(distant,null,new Rect(x,top,w,150-top));
                if(w%2==0) d.DrawRectangle(distant,null,new Rect(x+1,top-3,w-3,3));
                x+=w;
            }
            Brush body=Fade(night?"473462":"92597A",night?"392D57":"BF6E81");
            Brush edge=B(night?"97638C":"ED998B");
            Brush lamp=B(night?"FFD791":"FFC8A4"), dim=B(night?"AADE8592":"ADDA8997");
            // Rooftop setbacks and the warm face of the tallest Art Deco tower.
            Shape(d,body,"M376,149 V88 H379 V77 H382 V70 H385 V64 H388 V54 H390 V64 H393 V70 H396 V77 H399 V88 H402 V149 Z");
            Shape(d,edge,"M376,88 H379 V77 H382 V70 H385 V64 H388 V143 H376 Z");
            d.DrawLine(new Pen(body,1),new Point(389,46),new Point(389,57));
            Dot(d,B(night?"FF8A81":"F9766B"),389,46,1.25);
            for(int x=380;x<401;x+=4)
                for(int y=79+Math.Abs(388-x);y<134;y+=5)
                    d.DrawRectangle(random.Next(3)==0?lamp:dim,null,new Rect(x,y,1.4,2.45));
            Shape(d,body,"M235,147 V102 L244,96 V147 Z M250,147 V108 H253 V101 H258 V108 H261 V147 Z");
            Shape(d,edge,"M235,102 L238,100 V140 H235 Z M250,108 H253 V140 H250 Z");
            int[] roofs={137,127,136,119,126,130,123,135,129,133,125,120,127,131,119,111,123,105,99,114};
            for(int i=0;i<roofs.Length;i++)
            {
                int x=212+10*i, y=roofs[i];
                d.DrawRectangle(body,null,new Rect(x,y,10,150-y));
                d.DrawRectangle(edge,null,new Rect(x,y,2,150-y));
                for(int row=y+3;row<145;row+=4)
                for(int col=x+3;col<x+9;col+=3)
                    if(random.Next(4)!=0)
                        d.DrawRectangle(random.Next(2)==0?lamp:dim,null,new Rect(col,row,1.55,1.15));
            }
        }

        static void Wheel(DrawingContext d,bool night)
        {
            var center=new Point(339,102);
            Brush frame=B(night?"37264B":"854563");
            Brush light=B(night?"FFDA8E":"FFEAC9");
            Brush canopy=B(night?"F48F91":"C75859");
            var spoke=new Pen(B(night?"AFE697A6":"AC9E4F68"),.65);
            var steel=new Pen(frame,1.5);
            var wire=new Pen(light,.75);
            d.DrawEllipse(null,steel,center,34,34);
            d.DrawEllipse(null,wire,center,33,33);
            d.DrawEllipse(null,spoke,center,30,30);
            for(int i=0;i<18;i++)
            {
                double a=i*Math.PI/9, vx=Math.Sin(a), vy=-Math.Cos(a);
                double x=center.X+34*vx, y=center.Y+34*vy;
                d.DrawLine(spoke,center,new Point(x,y));
                d.DrawLine(spoke,new Point(x,y),
                    new Point(center.X+30*Math.Sin(a+Math.PI/9),center.Y-30*Math.Cos(a+Math.PI/9)));
                d.DrawLine(steel,new Point(x,y),new Point(x,y+3));
                d.DrawRoundedRectangle(frame,null,new Rect(x-2.35,y+2,4.7,4.6),1.2,1.2);
                d.DrawRoundedRectangle(light,null,new Rect(x-1.55,y+2.7,3.1,1.7),.45,.45);
                d.DrawRoundedRectangle(canopy,null,new Rect(x-2.65,y+1.35,5.3,1.45),.7,.7);
                Dot(d,light,x,y,.95);
            }
            Shape(d,frame,"M319,149 L337,101 H341 L359,149 H354 L339,108 324,149 Z");
            d.DrawGeometry(null,wire,Geometry.Parse("M322,148 L339,104 356,148"));
            Dot(d,frame,339,102,5);
            Dot(d,canopy,339,102,3.5);
            Dot(d,light,339,102,1.8);
        }

        static void Waterfront(DrawingContext d,bool night)
        {
            var random=new Random(507);
            Brush bank=B(night?"28203F":"673B5B"), quay=B(night?"47315A":"92516B");
            Brush lamp=B(night?"FFDC91":"FFE4AD");
            Brush lit=Glow(night?"D2FF9956":"A0FFCA79");
            d.DrawRectangle(Fade(night?"955979":"F9B899",night?"3C325F":"9D7099"),null,new Rect(0,150,408,30));
            d.DrawEllipse(Glow(night?"A6FFB66D":"DBFFE596"),null,new Point(280,150),59,49);
            Shape(d,quay,"M0,150 H210 L254,159 203,157 174,161 142,159 121,165 0,169 Z M326,150 H408 V165 H377 L389,162 351,159 357,156 335,156 345,154 Z");
            Brush cool=B(night?"8E493660":"71A35F84"), glint=B(night?"A5FFB68C":"C5FFF0C0");
            for(int i=0;i<116;i++)
            {
                double y=151+random.NextDouble()*29;
                double x=i<42 ? 280+(random.NextDouble()-.5)*(23+(y-150)*.8) : random.NextDouble()*408;
                d.DrawEllipse(i<42||i%5==0?glint:cool,null,new Point(x,y),1+random.NextDouble()*7,.3+random.NextDouble()*.43);
            }
            for(int x=229;x<408;x+=12)
            {
                if(x>261 && x<298) continue;
                for(int j=0;j<6;j++)
                    d.DrawEllipse(j%3==0?glint:cool,null,new Point(x+random.Next(-3,4),151+j*2),random.Next(1,4),.53);
            }
            // The riverside viaduct is deliberately below the date, even at the left edge.
            for(int x=-18;x<224;x+=50)
            {
                d.PushTransform(new TranslateTransform(x,150));
                Shape(d,bank,"M0,0 H50 V13 H47 C46,-.2 4,-.2 3,13 H0 Z");
                d.DrawRectangle(bank,null,new Rect(-4,12,8,2));
                d.Pop();
            }
            Shape(d,bank,"M222,151 V146 H245 V142 H254 V146 H319 V142 H360 V146 H380 V141 H408 V152 Z");
            d.DrawRectangle(quay,null,new Rect(0,149,408,1.5));
            for(int x=7;x<408;x+=15)
            {
                int y=x<223 ? 146 : 143;
                d.DrawRectangle(bank,null,new Rect(x-.5,y,1,150-y));
                Dot(d,lit,x,y,4.4);
                Dot(d,lamp,x,y,1.15);
            }
            // A river ferry and its wake.
            Shape(d,glint,"M188,172 L251,168 235,171 Z M224,174 L254,171 241,174 Z");
            Shape(d,bank,"M228,164 H265 L260,169 H234 Z M234,164 V159 H253 L258,164 Z M240,159 V156 H249 V159 Z");
            for(int i=0;i<5;i++) d.DrawRectangle(lamp,null,new Rect(236+i*3.7,160.5,2.5,1.7));
            Shape(d,bank,"M0,157 L19,160 23,158 40,164 64,165 87,173 132,180 H0 Z M408,163 L391,165 382,169 359,170 337,177 308,180 H408 Z");
        }

        public static void Draw(DrawingContext d,bool night)
        {
            d.PushClip(new RectangleGeometry(new Rect(0,0,408,180)));
            Sky(d,night);
            Skyline(d,night);
            Wheel(d,night);
            Waterfront(d,night);
            d.Pop();
        }
    }
}
