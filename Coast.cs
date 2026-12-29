using System;
using System.Windows;
using System.Windows.Media;

namespace Daymark
{
    internal static class Coast
    {
        static Color ColorOf(string hex) { return (Color)ColorConverter.ConvertFromString("#"+hex); }
        static Brush Ink(string hex) { return new SolidColorBrush(ColorOf(hex)); }
        static Brush Fade(string a, string b, double angle=90) { return new LinearGradientBrush(ColorOf(a),ColorOf(b),angle); }
        static Brush Glow(string center, string edge) { return new RadialGradientBrush(ColorOf(center),ColorOf(edge)); }
        static void Fill(DrawingContext d, Brush b, string path) { d.DrawGeometry(b,null,Geometry.Parse(path)); }
        static void Line(DrawingContext d, Brush b, double width, string path)
        {
            var pen=new Pen(b,width) { StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round, LineJoin=PenLineJoin.Round };
            d.DrawGeometry(null,pen,Geometry.Parse(path));
        }

        static void Sky(DrawingContext d, bool night, Random r)
        {
            d.DrawRectangle(Fade(night?"122136":"EAF7FD",night?"213C66":"AEDCF4",8),null,new Rect(0,0,408,180));
            d.DrawEllipse(Glow(night?"B9587BAD":"FCFFF4D6",night?"00587BAD":"00FFF4D6"),null,new Point(267,126),208,118);
            if(night)
            {
                var star=Ink("BCDAF3FF");
                for(int i=0;i<60;i++)
                {
                    double x=212+r.NextDouble()*196, y=38+r.NextDouble()*76;
                    double size=.25+r.NextDouble()*.5;
                    d.DrawEllipse(star,null,new Point(x,y),size,size);
                }
                Fill(d,Ink("DEF8FF"),"M238,52 L238.7,55 241,55.5 238.7,56 238,59 237.3,56 235,55.5 237.3,55 Z M369,68 L369.6,70.5 372,71 369.6,71.5 369,74 368.4,71.5 366,71 368.4,70.5 Z M297,40 L297.6,42.4 300,43 297.6,43.6 297,46 296.4,43.6 294,43 296.4,42.4 Z");
                d.DrawEllipse(Glow("80D5EDFF","00D5EDFF"),null,new Point(264,67),36,36);
                Fill(d,Ink("FFF6D8"),"M268,52 A15.5,15.5 0 1 0 279,70 A14,14 0 0 1 268,52 Z");
            }
            else
            {
                d.DrawEllipse(Glow("F7FFF4CB","00FFF4CB"),null,new Point(267,87),50,50);
                d.DrawEllipse(Fade("FFFDE5","FFE7A7"),null,new Point(267,87),19,19);
            }
            Fill(d,Ink(night?"403A567F":"AEFFFFFF"),
                "M195,102 Q204,101 219,100 Q225,94 234,96 C238,86 248,86 253,95 Q263,92 268,99 L290,101 Q239,104 195,102 Z "+
                "M352,91 L367,88 C369,81 377,79 382,82 C388,70 401,73 405,82 L408,82 V90 Z "+
                "M268,52 Q282,52 286,49 Q293,47 298,50 L319,52 Z");
            var gull=Ink(night?"CDD8E7F4":"3F6384");
            Line(d,gull,1.35,"M220,72 Q225,69 229,74 Q231,69 237,68 M239,80 Q243,79 245.5,82 Q247,78 251,78 M287,63 Q292,62 295,66 Q296,62 301,61");
            Line(d,gull,.95,"M228,88 Q231,87 233,89 Q234,86 237,86 M303,74 Q306,73 308,75 Q310,72 313,72");
        }

        static void Water(DrawingContext d, bool night, Random r)
        {
            Fill(d,Fade(night?"344F75":"A3C9D7",night?"456789":"E4E8D7"),
                "M120,157 Q167,143 188,137 L211,126 219,123 226,118 232,119 240,115 247,117 260,124 275,127 301,120 315,109 324,111 339,105 374,114 408,97 V163 Z");
            Fill(d,Fade(night?"355779":"9BCADB",night?"183557":"328EBA"),
                "M0,150 Q130,157 203,137 L239,126 H408 V180 H0 Z");
            Fill(d,Ink(night?"244366":"669EB7"),"M74,153 Q138,144 165,143 L186,138 199,139 215,133 226,132 238,128 246,128 255,132 L263,133 229,135 207,141 161,149 Z");
            Fill(d,Ink(night?"2D5570":"468A9E"),"M0,148 Q24,145 51,152 L78,151 103,155 134,157 84,159 12,155 0,156 Z M133,150 L167,142 183,143 194,140 204,144 218,144 222,146 189,145 Z");
            var sheen=Ink(night?"5468B5DB":"89E3FBFE");
            var glimmer=Ink(night?"ACCAEDFF":"DDFFF5CB");
            var dark=Ink(night?"35203B5D":"403F83A7");
            for(int i=0;i<140;i++)
            {
                double x=4+r.NextDouble()*316;
                double min=126+Math.Max(0,Math.Min(30,(245-x)*.26));
                double y=min+r.NextDouble()*(180-min);
                d.DrawEllipse(i%4==0?dark:sheen,null,new Point(x,y),1+r.NextDouble()*9,.16+r.NextDouble()*.52);
            }
            for(int i=0;i<42;i++)
            {
                double y=127+r.NextDouble()*51, x=265+(r.NextDouble()-.5)*(18+.65*(y-126));
                d.DrawEllipse(glimmer,null,new Point(x,y),1+r.NextDouble()*6,.25+r.NextDouble()*.57);
            }
            Line(d,Ink(night?"895687AC":"B7DBF6FF"),1.1,
                "M0,162 Q19,159 44,163 T95,165 M108,172 Q129,168 154,172 T204,173 M178,156 Q191,154 206,156 L222,156 M218,139 L244,139 M252,126 H307");
        }

        static void Tower(DrawingContext d, bool night)
        {
            var metal=Ink(night?"0D213B":"244A63");
            var white=Fade(night?"BBD1D9":"FFFEEC",night?"597A95":"CEDEE2",0);
            var shade=Ink(night?"3B5977":"A1C1CF");
            var red=Fade(night?"C65D4D":"FC7255",night?"8B3438":"C83E3B",0);
            var roof=Ink(night?"6B3040":"A33035");
            var lamp=Ink(night?"FFDA86":"476986");
            if(night)
            {
                var beam=new LinearGradientBrush(ColorOf("00FFE2A5"),ColorOf("A8FFE3A8"),0);
                Fill(d,beam,"M339,65 L212,91 202,124 339,69 Z");
                Fill(d,Fade("70FFE5A4","00FFE5A4",0),"M344,65 L408,63 V82 L344,68 Z");
                d.DrawEllipse(Glow("DAFFBE53","00FFBE53"),null,new Point(341,67),26,24);
            }
            // Keeper's cottage, set a little further back on the headland.
            Fill(d,white,"M353,111 L363,101 381,104 387,111 V124 H353 Z");
            Fill(d,shade,"M363,103 L386,112 V124 H364 Z");
            Fill(d,metal,"M377,99 H381 V108 H377 Z");
            Fill(d,red,"M350,112 L362,100 382,101 390,112 371,112 362,104 354,112 Z");
            Fill(d,roof,"M363,101 L382,101 390,112 372,112 Z");
            Fill(d,lamp,"M359,111 H363 V116 H359 Z M373,115 H377 V120 H373 Z M380,115 H384 V120 H380 Z");

            // White stone tower, red daymark and the shadow of the gallery.
            Fill(d,white,"M332,76 H350 L355,126 H326 Z");
            Fill(d,shade,"M345,76 H350 L355,126 H348 Z");
            Fill(d,red,"M330.4,89 Q341,91 351.3,89 L352.6,102 Q341,104 328.88,102 Z");
            Fill(d,roof,"M345.8,89.7 L351.3,89 352.6,102 346.6,102.8 Z");
            Fill(d,Ink(night?"79405E75":"5683A8B8"),"M331,77 L350,77 350.7,84 331.6,80 Z");
            Fill(d,metal,"M327,73 H355 V76 H352 L349,79 H333 L330,76 H327 Z M335,124 V116 A3.5,3.5 0 0 1 342,116 V124 Z M325,123 H356 V127 H325 Z");
            Fill(d,lamp,"M337,82 H340 V87 H337 Z M337,93 H340 V99 H337 Z M337,105 H340 V110 H337 Z");
            // Lantern room and thin balcony railing.
            Fill(d,metal,"M333,61 H349 V73 H333 Z");
            Fill(d,Fade(night?"FFFFDD":"FFF1B2",night?"FFC34A":"FFD373"),"M334.5,62 H347.5 V71 H334.5 Z");
            if(night) d.DrawEllipse(Glow("FFFFFBCC","00FFE486"),null,new Point(341,67),13,12);
            Line(d,metal,.95,"M328,73 V68 H333 M331,68 V73 M349,68 H354 V73 M351,68 V73 M338,62 V72 M344,62 V72 M341,53 V43");
            Fill(d,red,"M330,61 L341,51 352,61 Z M341,43 Q347,41 353,45 L346,47 341,46 Z");
            Fill(d,roof,"M341,51 L352,61 H345 Z");
            Line(d,metal,1.6,"M330,61 H352");
            d.DrawEllipse(metal,null,new Point(341,51),1.6,1.6);
        }

        static void Rocks(DrawingContext d, bool night, Random r)
        {
            var face=Ink(night?"1B354E":"496D80");
            var lit=Ink(night?"36506A":"83969B");
            var deep=Ink(night?"0C223C":"244A60");
            var grass=Ink(night?"275365":"428775");
            var tips=Ink(night?"3A6D79":"8DBB85");
            Fill(d,face,"M279,156 L292,146 296,145 302,133 315,129 320,124 348,121 372,123 391,113 408,109 V180 H338 L306,164 291,164 Z");
            Fill(d,lit,"M281,156 L292,146 297,146 302,134 318,130 312,143 303,143 301,149 292,154 Z M322,130 L338,126 332,136 320,139 312,155 312,143 Z M354,129 L371,126 362,137 351,145 Z");
            Fill(d,deep,"M290,161 L304,151 307,146 313,144 309,153 320,150 330,136 349,132 340,148 356,142 372,127 389,126 404,115 408,116 V180 H335 L323,166 Z M269,163 L275,157 282,157 288,163 Z M234,171 L242,167 250,171 Z");
            Fill(d,grass,"M297,138 Q306,125 322,123 L337,122 358,122 Q375,117 386,118 Q395,108 408,108 V134 Q399,136 392,132 L381,135 369,131 352,136 357,130 342,128 330,132 321,130 312,133 Z");
            Fill(d,tips,"M300,134 Q316,119 344,123 L364,122 377,120 391,116 381,123 362,125 350,124 328,127 321,126 Z");
            // White foam in the little coves at the foot of the cliff.
            Line(d,Ink(night?"6898B8":"E9FFFE"),1.25,
                "M271,155 L281,156 290,154 295,155 303,153 M258,163 Q266,164 274,163 L288,163 292,161 306,161 310,163 335,163 M227,172 Q241,170 253,172 M299,167 L322,167");
            Fill(d,deep,"M0,164 L13,161 24,164 35,163 54,171 69,170 79,174 95,175 107,180 H0 Z M275,180 L312,176 326,162 346,159 358,146 376,144 392,129 408,123 V180 Z");
            Fill(d,grass,"M0,164 Q10,152 20,161 L34,160 45,166 31,164 22,168 Z M315,177 Q325,160 341,159 Q353,147 366,149 L382,139 402,125 408,125 V157 L383,154 364,162 346,161 Z");
            for(int i=0;i<100;i++)
            {
                double x=322+r.NextDouble()*87, y=171-(x-322)*.48+r.NextDouble()*7;
                double h=1+r.NextDouble()*6;
                d.DrawLine(new Pen(i%3==0?tips:grass,.95),new Point(x,y),new Point(x-h*.56,y-h));
                if(i%5==0) d.DrawEllipse(Ink(night?"9CB5CB":"FFE5A1"),null,new Point(x-h*.56,y-h),1,.9);
            }
            Fill(d,Ink(night?"0A1C33":"173F53"),"M307,180 Q344,172 364,162 T408,149 V180 Z M0,170 L14,168 24,173 41,170 66,180 H0 Z");
        }

        public static void Draw(DrawingContext d, bool night)
        {
            d.PushClip(new RectangleGeometry(new Rect(0,0,408,180)));
            Sky(d,night,new Random(70));
            Water(d,night,new Random(71));
            Tower(d,night);
            Rocks(d,night,new Random(72));
            d.Pop();
        }
    }
}
