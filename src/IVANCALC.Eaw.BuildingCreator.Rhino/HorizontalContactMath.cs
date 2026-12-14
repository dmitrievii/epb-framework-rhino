using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.BuildingCreator.Rhino
{
    // Pure XY convex clipping. Coordinates remain in model units. A convex
    // trim is admitted only after the caller verifies its area against the CAD face.
    internal static class HorizontalContactMath
    {
        internal readonly record struct Point(double X, double Y);
        internal static double SignedArea(IReadOnlyList<Point> p)
        {
            if (p.Count < 3) return 0;
            double sum = 0;
            for (int i = 1; i + 1 < p.Count; i++) sum += Cross(p[0], p[i], p[i+1]);
            return sum / 2;
        }
        private static double Cross(Point a, Point b, Point p) => (b.X-a.X)*(p.Y-a.Y)-(b.Y-a.Y)*(p.X-a.X);
        private static double Dist2(Point a, Point b) => (a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y);
        private static List<Point> Clean(IEnumerable<Point> input, double eps)
        {
            var points = new List<Point>();
            foreach (Point p in input)
                if (points.Count == 0 || Dist2(points[^1],p)>eps*eps) points.Add(p);
            if (points.Count>1 && Dist2(points[0],points[^1])<=eps*eps) points.RemoveAt(points.Count-1);
            return points;
        }
        internal static bool TryConvex(IEnumerable<Point> input, double eps, out List<Point> points)
        {
            points = Clean(input,eps);
            if (points.Count<3 || points.Any(p=>!double.IsFinite(p.X)||!double.IsFinite(p.Y))) return false;
            double area=SignedArea(points);
            if (Math.Abs(area)<=eps*eps) return false;
            if (area<0) points.Reverse();
            // Every vertex must lie on the inside of every oriented edge;
            // this also rejects self-intersecting and concave loops.
            for (int i=0;i<points.Count;i++)
            {
                Point a=points[i], b=points[(i+1)%points.Count];
                double limit=eps*Math.Sqrt(Dist2(a,b));
                foreach (Point p in points) if (Cross(a,b,p)<-limit) return false;
            }
            return true;
        }
        // Project two parallel finite segments onto the first segment's axis.
        // End-only contact or nonparallel edges cannot establish a wall footprint.
        internal static bool TryParallelSpan(Point a, Point b, Point c, Point d, double eps,
            double minimumGap, double maximumGap, out Point[] strip)
        {
            strip = Array.Empty<Point>();
            double l = Math.Sqrt(Dist2(a,b)), k = Math.Sqrt(Dist2(c,d));
            if (l <= eps || k <= eps || !double.IsFinite(l) || !double.IsFinite(k)) return false;
            double ux=(b.X-a.X)/l, uy=(b.Y-a.Y)/l;
            double T(Point p) => (p.X-a.X)*ux+(p.Y-a.Y)*uy;
            double N(Point p) => -(p.X-a.X)*uy+(p.Y-a.Y)*ux;
            double nc=N(c), nd=N(d);
            if (Math.Abs(nc-nd)>eps) return false;
            double n=(nc+nd)/2;
            if (Math.Abs(n)<minimumGap || Math.Abs(n)>maximumGap) return false;
            double lo=Math.Max(0,Math.Min(T(c),T(d))), hi=Math.Min(l,Math.Max(T(c),T(d)));
            if (hi-lo<=eps) return false;
            Point At(double t,double offset)=>new Point(a.X+t*ux-offset*uy,a.Y+t*uy+offset*ux);
            strip=new[]{At(lo,0),At(hi,0),At(hi,n),At(lo,n)};
            return true;
        }

        private static List<Point> Clip(IReadOnlyList<Point> input, Point a, Point b, bool inside, double eps)
        {
            var output=new List<Point>();
            if (input.Count==0) return output;
            double Sign(Point p) => (inside?1:-1)*Cross(a,b,p);
            Point prev=input[^1]; double d0=Sign(prev);
            foreach (Point cur in input)
            {
                double d1=Sign(cur);
                if ((d0>=0)!=(d1>=0))
                {
                    double t=d0/(d0-d1);
                    output.Add(new Point(prev.X+t*(cur.X-prev.X),prev.Y+t*(cur.Y-prev.Y)));
                }
                if (d1>=0) output.Add(cur);
                prev=cur; d0=d1;
            }
            return Clean(output,eps);
        }
        // Sequential half-plane partition: outside pieces are mutually disjoint;
        // the remaining polygon after the final edge is exactly the intersection.
        internal static List<Point> Partition(IReadOnlyList<Point> source, IReadOnlyList<Point> cutter,
            double eps, out List<List<Point>> residual)
        {
            residual=new List<List<Point>>();
            var remaining=source.ToList();
            for (int i=0;i<cutter.Count && remaining.Count>=3;i++)
            {
                Point a=cutter[i], b=cutter[(i+1)%cutter.Count];
                var outside=Clip(remaining,a,b,false,eps);
                if (outside.Count>=3 && Math.Abs(SignedArea(outside))>eps*eps) residual.Add(outside);
                remaining=Clip(remaining,a,b,true,eps);
            }
            return remaining.Count>=3 && Math.Abs(SignedArea(remaining))>eps*eps ? remaining : new List<Point>();
        }
    }
}
