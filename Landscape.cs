using System;
using System.Windows;
using System.Windows.Media;

namespace Daymark
{
    // A fixed vector scene so the clock stays sharp at different display scales.
    internal static class Landscape
    {
        static Color ColorOf(string hex) { return (Color)ColorConverter.ConvertFromString("#" + hex); }
        static Brush Ink(string hex) { return new SolidColorBrush(ColorOf(hex)); }
        static Brush Fade(string top, string bottom) { return new LinearGradientBrush(ColorOf(top), ColorOf(bottom), 90); }
        static void Shape(DrawingContext d, Brush b, string path) { d.DrawGeometry(b, null, Geometry.Parse(path)); }
        static void Pine(DrawingContext d, Brush ink, double x, double y, double h)
        {
            d.PushTransform(new TranslateTransform(x, y));
            d.PushTransform(new ScaleTransform(h / 48, h / 48));
            Shape(d, ink, "M 0,-48 L -3,-34 -1.4,-35 -5,-27 -2.2,-28 -7,-19 -3,-21 -9,-10 -4.8,-12 -11,-3 -1,-5 -1,0 1,0 1,-5 10,-3 5,-12 9,-10 3.2,-21 7,-19 2.6,-28 5,-27 1.4,-35 3,-34 Z");
            d.Pop(); d.Pop();
        }

        public static void Draw(DrawingContext d,bool night)
        {
            var r = new Random(43);
            if(night)
            {
                d.DrawRectangle(Fade("10212E","275659"),null,new Rect(0,0,408,180));
                var stars=new Random(3);
                for(int i=0;i<72;i++) {
                    double x=stars.Next(0,408),y=stars.Next(1,125);
                    if(x<215 && y>38 || x>220 && y<40) continue;
                    var radius=stars.NextDouble()*.7+.18;
                    d.DrawEllipse(Ink("AEE6F4E7"),null,new Point(x,y),radius,radius);
                }
                d.DrawEllipse(Ink("14DDFCDC"),null,new Point(303,81),36,36);
                d.DrawEllipse(Ink("20DDFCDC"),null,new Point(303,81),28,28);
                d.DrawEllipse(Fade("FFFCDE","C7EED2"),null,new Point(303,81),21,21);
                Shape(d,Ink("45B8D9C5"),"M220,61 L221,68 226,69 221,70 220,77 219,70 214,69 219,68 Z M265,46 L266,49 269,50 266,51 265,54 264,51 261,50 264,49 Z");
                Shape(d,Fade("3C6266","648D82"),"M98,162 L181,140 227,109 237,114 256,99 270,104 293,118 304,112 327,101 344,88 357,91 392,73 408,76 408,158 Z");
                Shape(d,Fade("2F565B","49756A"),"M99,163 L171,147 204,128 243,114 271,128 298,139 334,119 369,102 408,92 408,160 Z");
                Shape(d,Fade("51887D","1E414B"),"M0,151 L408,143 408,180 0,180 Z");
                Shape(d,Ink("264F4D"),"M0,150 Q28,140 74,147 T134,145 L165,137 178,139 193,136 208,132 221,135 240,141 255,145 208,147 172,151 79,161 0,161 Z");
                Shape(d,Fade("214743","34635C"),"M408,96 L369,111 349,116 331,131 292,140 250,145 408,148 Z");
            }
            else
            {
                var sky = new LinearGradientBrush();
                sky.StartPoint = new Point(0.12, 0); sky.EndPoint = new Point(.83, .94);
                sky.GradientStops.Add(new GradientStop(ColorOf("EAF3EE"), 0));
                sky.GradientStops.Add(new GradientStop(ColorOf("FCF3D9"), .62));
                sky.GradientStops.Add(new GradientStop(ColorOf("FAD0A2"), 1));
                d.DrawRectangle(sky, null, new Rect(0, 0, 408, 180));
                d.DrawEllipse(Ink("2FFFBF6A"), null, new Point(303, 81), 34, 34);
                d.DrawEllipse(Fade("FFB361", "FF9063"), null, new Point(303, 81), 26, 26);
                Shape(d, Ink("8CFFF9E2"), "M307,86 L353,85 Q362,80 369,83 L408,84 L408,87 Z M189,103 L241,101 Q256,97 266,102 L293,104 Z");
                var bird = new Pen(Ink("465F56"), 1.45) {StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round};
                d.DrawGeometry(null, bird, Geometry.Parse("M212,68 Q217,66 221,71 Q222,66 228,64 M237,55 Q241,53 244,57 Q245,53 249,52 M249,73 Q252,72 255,75 Q256,72 259,71"));
                Shape(d, Fade("ADAFA0", "FBE3BD"), "M106,159 L177,130 197,124 211,115 216,116 237,108 243,108 250,105 259,111 265,113 280,120 290,119 301,112 309,111 322,100 334,91 337,92 346,86 370,69 391,74 408,69 408,160 Z");
                Shape(d, Fade("7EA398","D7D9B6"), "M115,156 L181,140 194,137 212,128 222,129 242,121 252,116 264,118 275,117 288,120 307,130 328,123 366,114 408,88 408,158 Z");
                Shape(d, Fade("518779", "A7C1A4"), "M245,152 Q263,134 302,125 L321,116 331,113 345,102 357,100 368,91 389,84 394,85 408,78 408,157 Z");
                Shape(d, Fade("FCEDC9", "98C1AC"), "M0,152 Q91,152 125,149 Q242,144 408,146 L408,180 0,180 Z");
                Shape(d, Ink("98B6A1"), "M0,150 Q28,140 74,147 T134,145 L165,137 178,139 193,136 208,132 221,135 240,141 255,145 208,147 172,151 79,161 0,161 Z");
                Shape(d, Fade("337768","77A38C"), "M408,95 L389,100 368,114 352,117 329,131 308,135 290,141 257,145 408,147 Z");
            }
                var green = Ink(night?"285149":"3F7967");
                for (int i=0; i<32; i++)
                {
                    double t = r.NextDouble();
                    Pine(d, green, 318+90*t, 139-39*t, 4+r.NextDouble()*11);
                }
                for (int i=0; i<92; i++)
                {
                    double x = r.NextDouble()*400, y = 147+r.NextDouble()*32;
                    var shine = x > 251 && x < 318 ? Ink("C0FFF1C5") : Ink(night?"5084B4A7":"85F9F6DC");
                    d.DrawEllipse(shine, null, new Point(x, y), 1+r.NextDouble()*11, .25+r.NextDouble()*.46);
                }
                // A small lateen sail on the lake.
                Shape(d, Ink("FFFDF0"), "M274,151 L274,128 262,151 Z M276,151 L276,135 282,151 Z");
                Shape(d, Ink("AB6441"), "M260,153 L285,153 281,156 264,156 Z");
                Shape(d, Ink(night?"1A4140":"669677"), "M0,153 Q39,145 79,158 L114,164 160,169 0,173 Z");
                var mid = Ink(night?"163838":"276357");
                Shape(d, mid, "M408,133 Q384,129 357,144 T300,158 L319,160 408,164 Z");
                for(int i=0; i<17; i++) {
                    double t=r.NextDouble();
                    Pine(d, mid, 333+74*t,154-20*t,9+r.NextDouble()*27);
                }
                var dark = Ink(night?"0B2428":"174D44");
                Shape(d, dark, "M408,123 L393,136 380,149 362,154 352,165 336,168 307,172 291,177 244,180 408,180 Z M0,144 Q23,149 35,158 Q52,156 71,163 L124,175 183,180 0,180 Z");
                Pine(d, dark, 401, 153, 83); Pine(d, dark, 383, 163, 63); Pine(d, dark, 370, 167, 39);
                Pine(d, dark, 351, 171, 25); Pine(d, dark, 339, 173, 15); Pine(d, dark, 328, 175, 13);
                Pine(d, dark, 6, 158, 33); Pine(d, dark, 15, 157, 21); Pine(d, dark, 27, 162, 14);
        }
    }
}
