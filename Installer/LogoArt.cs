using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Xml;

// Only the rounded panels and arrow strokes in the bundled Logo.svg are supported.
public static class LogoArt
{
    public static void Draw(Graphics g,XmlDocument svg,Rectangle bounds)
    {
        var state=g.Save();
        try {
            g.TranslateTransform(bounds.X,bounds.Y);
            g.ScaleTransform(bounds.Width/256f,bounds.Height/256f);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            foreach(XmlElement rect in svg.GetElementsByTagName("rect")){
                int x=int.Parse(rect.GetAttribute("x")),y=int.Parse(rect.GetAttribute("y"));
                int w=int.Parse(rect.GetAttribute("width")),h=int.Parse(rect.GetAttribute("height"));
                int d=2*int.Parse(rect.GetAttribute("rx"));
                string id=rect.GetAttribute("fill").Split('#',')')[1];
                var stops=svg.SelectNodes("//*[@id='"+id+"']/*");
                var a=ColorTranslator.FromHtml(stops[0].Attributes["stop-color"].Value);
                var b=ColorTranslator.FromHtml(stops[1].Attributes["stop-color"].Value);
                using(var p=new GraphicsPath())
                using(var brush=new LinearGradientBrush(new PointF(0,0),new PointF(1,1),a,b)){
                    p.AddArc(x,y,d,d,180,90);
                    p.AddArc(x+w-d,y,d,d,270,90);
                    p.AddArc(x+w-d,y+h-d,d,d,0,90);
                    p.AddArc(x,y+h-d,d,d,90,90);
                    p.CloseFigure();
                    using(var matrix=new Matrix(w,0,0,h,x,y))brush.Transform=matrix;
                    brush.WrapMode=WrapMode.TileFlipXY;
                    g.FillPath(brush,p);
                }
            }
            foreach(XmlElement arrow in svg.GetElementsByTagName("polyline")){
                var points=Array.ConvertAll(arrow.GetAttribute("points").Split(' '),delegate(string pair){
                    var xy=pair.Split(',');
                    return new Point(int.Parse(xy[0]),int.Parse(xy[1]));
                });
                using(var pen=new Pen(ColorTranslator.FromHtml(arrow.GetAttribute("stroke")),int.Parse(arrow.GetAttribute("stroke-width")))){
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    pen.LineJoin=LineJoin.Round;
                    g.DrawLines(pen,points);
                }
            }
        } finally {g.Restore(state);}
    }
}
