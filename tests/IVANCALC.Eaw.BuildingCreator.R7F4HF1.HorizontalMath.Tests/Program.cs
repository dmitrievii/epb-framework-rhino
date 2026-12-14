using IVANCALC.BuildingCreator.Rhino;
using P = IVANCALC.BuildingCreator.Rhino.HorizontalContactMath.Point;
const double eps = 1e-8;
int count=0;
void Check(bool condition,string name){if(!condition)throw new Exception(name);count++;}
double Area(IReadOnlyList<P> p)=>Math.Abs(HorizontalContactMath.SignedArea(p));
P[] Rect(double x,double y,double w,double h)=>new[]{new P(x,y),new P(x+w,y),new P(x+w,y+h),new P(x,y+h)};
P[] Rotate(IEnumerable<P> pts,double angle)=>pts.Select(p=>new P(1000+p.X*Math.Cos(angle)-p.Y*Math.Sin(angle),-2000+p.X*Math.Sin(angle)+p.Y*Math.Cos(angle))).ToArray();
void Case(P[] a,P[] b,double expected,string name)
{
 Check(HorizontalContactMath.TryConvex(a,eps,out var pa),name+" A convex");
 Check(HorizontalContactMath.TryConvex(b,eps,out var pb),name+" B convex");
 var ab=HorizontalContactMath.Partition(pa,pb,eps,out var ra);
 var ba=HorizontalContactMath.Partition(pb,pa,eps,out var rb);
 Check(Math.Abs(Area(ab)-expected)<1e-7,name+" overlap A");
 Check(Math.Abs(Area(ba)-expected)<1e-7,name+" overlap B");
 Check(Math.Abs(Area(pa)-Area(ab)-ra.Sum(Area))<1e-7,name+" closure A");
 Check(Math.Abs(Area(pb)-Area(ba)-rb.Sum(Area))<1e-7,name+" closure B");
 var parts=ra.Concat(new[]{ab}).Where(p=>p.Count>=3).ToArray();
 for(int i=0;i<parts.Length;i++)for(int j=i+1;j<parts.Length;j++)
   Check(Area(HorizontalContactMath.Partition(parts[i],parts[j],eps,out _))<1e-7,name+" disjoint residuals");
}
Case(Rect(0,0,4,5),Rect(0,0,4,5),20,"full");
Case(Rect(0,0,4,5),Rect(1,1,2,2),4,"partial inside");
Case(Rect(0,0,4,5),Rect(3,2,2,4),3,"partial edge");
Case(Rect(0,0,4,5),Rect(4,0,2,5),0,"edge touch");
Case(Rect(0,0,4,5),Rect(5,0,2,5),0,"disjoint");
Case(Rotate(Rect(0,0,4,5),0.37),Rotate(Rect(1,1,2,2),0.37).Reverse().ToArray(),4,"rotated reversed");
Case(Rect(0,0,4,4),new[]{new P(2,-1),new P(5,2),new P(2,5),new P(-1,2)},14,"differently rotated");
Check(!HorizontalContactMath.TryConvex(new[]{new P(0,0),new P(3,0),new P(1,1),new P(3,3),new P(0,3)},eps,out _),"concavity not admitted");
Check(!HorizontalContactMath.TryConvex(new[]{new P(0,0),new P(3,3),new P(3,0),new P(0,3)},eps,out _),"self intersection not admitted");
var random=new Random(322);
for(int i=0;i<100;i++)
{
 double x=random.NextDouble()*6-1,y=random.NextDouble()*6-1,w=random.NextDouble()*4+0.1,h=random.NextDouble()*4+0.1;
 double expected=Math.Max(0,Math.Min(4,x+w)-Math.Max(0,x))*Math.Max(0,Math.Min(5,y+h)-Math.Max(0,y));
 double angle=random.NextDouble()*Math.PI;
 Case(Rotate(Rect(0,0,4,5),angle),Rotate(Rect(x,y,w,h),angle),expected,"random rotated "+i);
}
// Simulate sequential one-to-many partition using actual production planar kernel.
var remain=new List<List<P>>{Rect(0,0,9,4).ToList()};double sum=0;
for(int i=0;i<3;i++){
 var next=new List<List<P>>();foreach(var part in remain){var match=HorizontalContactMath.Partition(part,Rect(i*3,0,3,4),eps,out var rest);sum+=Area(match);next.AddRange(rest);}remain=next;
 Check(Math.Abs(sum+remain.Sum(Area)-36)<1e-7,"one to many closure "+i);
}
Check(Math.Abs(sum-36)<1e-7&&remain.Count==0,"one to many all covered");
Console.WriteLine($"HorizontalContactMath PASS {count}/{count} assertions (pure planar math; not Rhino runtime)");
