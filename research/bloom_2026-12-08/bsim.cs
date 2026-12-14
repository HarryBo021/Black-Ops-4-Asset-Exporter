using System;using System.Globalization;
public static class BSim{
 // 1080p units, quarter-res bloom grid; disc source on black. BO3: zm_factory block from zm_brutus.ff
 static double[] wt={.0532,.1063,.2127,.319,.4253}, rad={6,12,24,48,96};
 static double Cap(double L){ double t=Math.Max(L-1.5,1.5e-5)/(L+1.5e-5); double v=L*t; double y=v*0.01; if(y>.5){ double q=.5+.5*(1-1/(1+2*(y-.5))); v*=q/y; } return v; }
 static double Curve(double v){ v=v*1.1345/0.18; return Math.Pow(v,v<1?1.3236:1/1.3236)*0.18; }
 static double Tone(double s){ double x=Math.Log(s+0.00873,2)*0.072703+0.598206; x=Math.Min(1,Math.Max(0,x)); double y=((((7.712947*x-19.311527)*x+14.275167)*x-2.490045)*x+0.878083)*x-0.06691; return Math.Min(1,Math.Max(0,y)); }
 static double Oetf(double v){ return v<=.018?4.5*v:1.099*Math.Pow(v,.45)-.099; }
 static double Disp(double scene,double b){ double x=b/(1+b); x=Math.Pow(x,2.194); double o=Oetf(Math.Min(1,x*1)); double t=Tone(scene); return t+o-t*o; }
 public static void Run(double discR,double V,bool cap,double tex0,out double[] prof){
  int n=270,m=480; double[,] src=new double[n,m]; // 1/4 res of 1080p: pixel = 4 px
  double cx=m/2.0,cy=n/2.0; for(int y=0;y<n;y++)for(int x=0;x<m;x++){ double d=Math.Sqrt((x-cx)*(x-cx)+(y-cy)*(y-cy))*4; double L=Src(d,discR,V); src[y,x]=Curve(cap?Cap(L):L); if(L<=0)src[y,x]=0; }
  double[] acc=new double[m/2]; for(int l=0;l<5;l++){ double sg=rad[l]/4*0.6+0.3; int R=(int)Math.Ceiling(sg*3); var k=new double[2*R+1]; double sum=0; for(int i=-R;i<=R;i++){ k[i+R]=Math.Exp(-i*i/(2*sg*sg)); sum+=k[i+R]; } for(int i=0;i<k.Length;i++)k[i]/=sum;
   var tmp=new double[n,m]; for(int y=0;y<n;y++)for(int x=0;x<m;x++){ double a=0; for(int i=-R;i<=R;i++){ int q=x+i; if(q>=0&&q<m)a+=src[y,q]*k[i+R]; } tmp[y,x]=a; }
   int yy=(int)cy; for(int x=0;x<m/2;x++){ double a=0; int xx=(int)cx+x; if(xx>=m)break; for(int i=-R;i<=R;i++){ int q=yy+i; if(q>=0&&q<n)a+=tmp[q,xx]*k[i+R]; } acc[x]+=a*wt[l]; } }
  prof=new double[m/2]; for(int x=0;x<m/2;x++) prof[x]=Disp(Src(x*4,discR,V),acc[x]); }
 // card: tex rgb ~ alpha, radial; dissolve D=sat(2.55*(a-.302)); a = 1-d/R ; glow = tex*D^2
 static double Src(double d,double R,double V){ double a=Math.Max(0,1-d/R); double D=Math.Min(1,Math.Max(0,2.55*(a-.302))); return V*a*D*D; }
 public static void Main(){ var I=CultureInfo.InvariantCulture; foreach(double R in new[]{40.0,90.0}) { Console.WriteLine("card radius "+R+" px at 1080p (lit part = inner 70%)"); Console.WriteLine("  scaleRGB  | BO3 as it is: radius >50% / >20% screen brightness | BO3 + BO4 cap: >50% / >20%");
   foreach(double S in new[]{1.0,4,16,64,100,256,1024,4096,16384,65536}){ double V=S*.575*.22; double[] a,b; Run(R,V,false,0,out a); Run(R,V,true,0,out b); Console.WriteLine(string.Format(I,"  {0,8} | {1,5} / {2,5} px | {3,5} / {4,5} px",S,Rd(a,.5),Rd(a,.2),Rd(b,.5),Rd(b,.2))); } } }
 static int Rd(double[] p,double t){ int r=0; for(int i=0;i<p.Length;i++) if(p[i]>=t) r=(i+1)*4; return r; } }