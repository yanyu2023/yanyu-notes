using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SimpleSticky
{
    /// <summary>
    /// 待办标记（方框 / 圆圈 + 对勾）的矢量绘制。
    /// 不依赖字体里是否有 ☐ ☑ ◯ ◉ 这些字符，避免在缺字体的系统上显示成方块。
    /// </summary>
    internal static class MarkerPainter
    {
        internal static void Draw(DrawingContext context, Rect box, bool isCircle, bool isChecked, IBrush brush, double thickness)
        {
            Pen pen = new Pen(brush, thickness);

            if (isCircle)
            {
                context.DrawEllipse(null, pen, box.Center, box.Width / 2, box.Height / 2);
            }
            else
            {
                double radius = box.Width * 0.18;
                context.DrawRectangle(null, pen, new RoundedRect(box, radius, radius));
            }

            if (!isChecked)
            {
                return;
            }

            double w = box.Width;
            double h = box.Height;
            Point p1 = new Point(box.Left + w * 0.22, box.Top + h * 0.52);
            Point p2 = new Point(box.Left + w * 0.42, box.Top + h * 0.74);
            Point p3 = new Point(box.Left + w * 0.78, box.Top + h * 0.26);

            Pen checkPen = new Pen(brush, thickness * 1.15);
            context.DrawLine(checkPen, p1, p2);
            context.DrawLine(checkPen, p2, p3);
        }
    }

    /// <summary>菜单里用的待办标记预览。</summary>
    internal sealed class MarkerPreview : Control
    {
        private readonly bool isCircle;
        private readonly bool isChecked;
        private readonly IBrush brush;

        internal MarkerPreview(bool isCircle, bool isChecked, IBrush brush)
        {
            this.isCircle = isCircle;
            this.isChecked = isChecked;
            this.brush = brush;
            Width = 15;
            Height = 15;
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        }

        public override void Render(DrawingContext context)
        {
            MarkerPainter.Draw(context, new Rect(1, 1, 13, 13), isCircle, isChecked, brush, 1.3);
        }
    }
}
