using System.Windows;
using System.Windows.Media;

namespace Daymark
{
    internal static class Scenes
    {
        static readonly ImageSource[,] cache=new ImageSource[3,2];
        public static ImageSource Art(int scene,bool dark)
        {
            int index=dark?1:0;
            if(cache[scene,index]!=null) return cache[scene,index];
            var drawing=new DrawingGroup();
            using(var d=drawing.Open()) {
                switch(scene) {
                    case 1: Coast.Draw(d,dark); break;
                    case 2: City.Draw(d,dark); break;
                    default: Landscape.Draw(d,dark); break;
                }
            }
            drawing.ClipGeometry=new RectangleGeometry(new Rect(0,0,408,180));
            drawing.Freeze();
            var image=new DrawingImage(drawing);
            image.Freeze();
            cache[scene,index]=image;
            return image;
        }
    }
}
