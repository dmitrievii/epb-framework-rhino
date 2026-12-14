using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Epb.Iso52022;

public static class Iso52022Optics
{
    public static Iso52022OpticalSolution Eq1To4Solve(IReadOnlyList<Iso52022OpticalLayer> layers,Iso52022OpticalBand band)
    {
        if(layers.Count==0) throw new ArgumentException("At least one layer required."); foreach(var l in layers) l.Validate();
        var props=layers.Select(x=>band==Iso52022OpticalBand.Solar?x.Solar:x.Visible).ToArray();
        var front=Solve(props,1,0);
        var reverse=Solve(props,0,1);
        var backReflectance=reverse.Forward[^1]; // ISO 52022-3 reverse boundary procedure: rho' = I_n for I0=0, I'n=1.
        return new Iso52022OpticalSolution(front.Forward,front.Backward,front.Absorptance,front.Forward[^1],front.Backward[0],backReflectance);
    }

    public static EpbBidirectionalOpticalProperties IntegrateSpectralProperties(IReadOnlyList<Iso52022SpectralPoint> points)
    {
        if(points.Count==0) throw new ArgumentException("At least one spectral point required.");
        double w=0,tf=0,tb=0,rf=0,rb=0;
        foreach(var p in points){ Iso52022Math.Positive(p.WavelengthMicrometres,nameof(p.WavelengthMicrometres)); Iso52022Math.NonNegative(p.Weight,nameof(p.Weight)); p.Properties.Validate("SpectralPoint"); w+=p.Weight; tf+=p.Weight*p.Properties.TransmittanceFront;tb+=p.Weight*p.Properties.TransmittanceBack;rf+=p.Weight*p.Properties.ReflectanceFront;rb+=p.Weight*p.Properties.ReflectanceBack; }
        if(!(w>0)) throw new ArgumentException("Spectral weights must have positive sum.");
        return new(tf/w,tb/w,rf/w,rb/w);
    }

    private sealed record Raw(double[] Forward,double[] Backward,double[] Absorptance);
    private static Raw Solve(EpbBidirectionalOpticalProperties[] p,double incidentForward,double incidentBackward)
    {
        int n=p.Length,N=2*n; var A=new double[N,N]; var b=new double[N];
        int Fi(int j)=>j-1; int Bi(int boundary)=>n+boundary;
        int row=0;
        for(int j=1;j<=n;j++)
        {
            var x=p[j-1];
            A[row,Fi(j)]=1;
            if(j==1)b[row]+=x.TransmittanceFront*incidentForward; else A[row,Fi(j-1)]-=x.TransmittanceFront;
            if(j==n)b[row]+=x.ReflectanceBack*incidentBackward; else A[row,Bi(j)]-=x.ReflectanceBack;
            row++;
            A[row,Bi(j-1)]=1;
            if(j==1)b[row]+=x.ReflectanceFront*incidentForward; else A[row,Fi(j-1)]-=x.ReflectanceFront;
            if(j==n)b[row]+=x.TransmittanceBack*incidentBackward; else A[row,Bi(j)]-=x.TransmittanceBack;
            row++;
        }
        var sol=Linear.Solve(A,b); var f=new double[n+1];var back=new double[n+1]; f[0]=incidentForward;back[n]=incidentBackward;
        for(int j=1;j<=n;j++)f[j]=sol[Fi(j)];for(int j=0;j<n;j++)back[j]=sol[Bi(j)];
        var alpha=new double[n];
        for(int j=1;j<=n;j++) alpha[j-1]=(1-p[j-1].ReflectanceFront-p[j-1].TransmittanceFront)*f[j-1]+(1-p[j-1].ReflectanceBack-p[j-1].TransmittanceBack)*back[j];
        return new(f,back,alpha);
    }
}

internal static class Linear
{
    public static double[] Solve(double[,] matrix,double[] vector)
    {
        int n=vector.Length;var a=(double[,])matrix.Clone();var b=(double[])vector.Clone();
        for(int k=0;k<n;k++)
        {
            int pivot=k;double max=Math.Abs(a[k,k]);for(int i=k+1;i<n;i++){var x=Math.Abs(a[i,k]);if(x>max){max=x;pivot=i;}}
            if(max<1e-14) throw new InvalidOperationException("Singular linear system.");
            if(pivot!=k){for(int j=k;j<n;j++)(a[k,j],a[pivot,j])=(a[pivot,j],a[k,j]);(b[k],b[pivot])=(b[pivot],b[k]);}
            for(int i=k+1;i<n;i++){var f=a[i,k]/a[k,k];if(f==0)continue;a[i,k]=0;for(int j=k+1;j<n;j++)a[i,j]-=f*a[k,j];b[i]-=f*b[k];}
        }
        var xout=new double[n];for(int i=n-1;i>=0;i--){double s=b[i];for(int j=i+1;j<n;j++)s-=a[i,j]*xout[j];xout[i]=s/a[i,i];}return xout;
    }
}
