using NeptuneEvo.Core;
int checks=0;
void Check(bool value,string name){if(!value)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);checks++;}
var zero=new MileagePoint(0,0,0);
Check(VehicleMileageRules.TryMeasure(zero,new MileagePoint(20,0,0),1000,out int all,out int road)&&all==2000&&road==2000,"20m/s for one measured second is exactly 20m, not client 5x");
Check(VehicleMileageRules.TryMeasure(zero,new MileagePoint(20,0,0),500,out all,out road)&&all==2000&&road==2000,"elapsed time bounds distance rather than multiplying distance");
Check(!VehicleMileageRules.TryMeasure(zero,new MileagePoint(2000,0,0),1000,out _,out _),"teleport rejected");
Check(!VehicleMileageRules.TryMeasure(zero,new MileagePoint(20,0,0),1,out _,out _),"burst timer/duplicate timestamp rejected");
Check(!VehicleMileageRules.TryMeasure(zero,new MileagePoint(20,0,0),5000,out _,out _),"large timer gap resets distance");
Check(!VehicleMileageRules.TryMeasure(zero,new MileagePoint(double.NaN,0,0),1000,out _,out _),"nonfinite position rejected");
Check(!VehicleMileageRules.TryMeasure(zero,new MileagePoint(1000001,0,0),1000,out _,out _),"out-of-world coordinates rejected");
Check(VehicleMileageRules.TryMeasure(zero,new MileagePoint(.08,0,0),1000,out all,out road)&&all==0&&road==0,"sub-jitter stationary has no mileage");
Check(VehicleMileageRules.TryMeasure(zero,new MileagePoint(110,0,0),1000,out all,out road)&&all==11000&&road==-1,"air/high pace may count total but not taxi fare");
Check(VehicleMileageRules.TryMeasure(zero,new MileagePoint(20,0,40),1000,out all,out road)&&all>2000&&road==-1,"vertical jump does not count taxi");
Check(VehicleMileageRules.TryMeasure(zero,new MileagePoint(20,0,4),1000,out all,out road)&&all>2000&&road==2000,"road hill preserves horizontal measured taxi distance");
uint cm=99000;int km=0;VehicleMileageRules.AddTotal(ref cm,ref km,2000);Check(cm==101000&&km==1,"total carries kilometer remainder");
cm=uint.MaxValue-100;km=int.MaxValue;VehicleMileageRules.AddTotal(ref cm,ref km,1000);Check(cm==uint.MaxValue&&km==int.MaxValue,"total saturates rather than overflow");
cm=100;km=0;VehicleMileageRules.AddTotal(ref cm,ref km,-100);Check(cm==100&&km==0,"negative distance cannot increase odometer");
int remainder=0,units=0;for(int i=0;i<50;i++)units+=VehicleMileageRules.ConsumeFare(ref remainder,2000);
Check(units==1&&remainder==0,"50 measured 20m segments charge one whole km");
Check(VehicleMileageRules.ConsumeFare(ref remainder,50000)==0&&remainder==50000,"half km held but not charged");
Check(VehicleMileageRules.ConsumeFare(ref remainder,-1)==0&&remainder==0,"teleport/ride reset drops prior fare remainder");
Check(VehicleMileageRules.ConsumeFare(ref remainder,50000)==0&&VehicleMileageRules.ConsumeFare(ref remainder,50000)==1&&remainder==0,"new ride remainder measured separately and consumed once");
Check(VehicleMileageRules.TryFarePrice(1,out int price)&&price==30,"original exact $30/km");
Check(!VehicleMileageRules.TryFarePrice(0,out _)&&!VehicleMileageRules.TryFarePrice(-1,out _)&&!VehicleMileageRules.TryFarePrice(int.MaxValue,out _),"invalid/forged huge fare rejected");
// Cleanup must use the same snapshot/equality semantics as the previous array Contains.
var first=new DriverIdentity(1);var second=new DriverIdentity(2);
var sameIdReconnect=new DriverIdentity(1);
var gone=new DriverIdentity(3);
Check(VehicleMileageRules.FindDisconnected(new[]{first,second},new[]{gone,first,sameIdReconnect}).SequenceEqual(new[]{gone,sameIdReconnect}),"disconnect and same-ID reconnect clean exact old player only, in existing order");
Check(!VehicleMileageRules.FindDisconnected(new[]{first,second},Array.Empty<DriverIdentity>()).Any(),"empty driver tracking needs no cleanup");
Check(VehicleMileageRules.FindDisconnected(Array.Empty<DriverIdentity>(),new[]{second,first}).SequenceEqual(new[]{second,first}),"no players online cleans all previous drivers in snapshot order");
Check(VehicleMileageRules.FindDisconnected(new[]{new ValueDriver(1)},new[]{new ValueDriver(1),new ValueDriver(2)}).Select(x=>x.Id).SequenceEqual(new[]{2}),"cleanup uses identical default equality semantics");
var sparseSnapshot=Enumerable.Range(0,1000).Select(i=>new ProbeDriver(i)).ToArray();
var sparseTracked=sparseSnapshot.Take(100).ToArray();
ProbeDriver.HashCalls=0;
Check(!VehicleMileageRules.FindDisconnected(sparseSnapshot,sparseTracked).Any()&&ProbeDriver.HashCalls==0,"sparse driver list avoids allocating a full hash index");
ProbeDriver.HashCalls=0;
Check(!VehicleMileageRules.FindDisconnected(sparseSnapshot,sparseSnapshot.Take(500).ToArray()).Any()&&ProbeDriver.HashCalls>=1000,"dense driver list builds one hash index");
foreach(int n in new[]{500,1000})
foreach(int d in new[]{0,n/10,n/2,n})
{
    var snapshot=Enumerable.Range(0,n).Select(i=>new DriverIdentity(i)).ToArray();
    var tracked=Enumerable.Range(0,d).Select(i=>i%10==0?new DriverIdentity(i):snapshot[i]).ToArray();
    var expected=tracked.Where(x=>!snapshot.Contains(x)).ToArray();
    Check(VehicleMileageRules.FindDisconnected(snapshot,tracked).SequenceEqual(expected),$"membership results equal old algorithm for {n} players / {d} drivers");
}
Console.WriteLine($"{checks} mileage and fare pure checks passed");


if(args.Contains("--benchmark"))
{
    Console.WriteLine("players drivers | old us/tick new us/tick | old B/tick new B/tick (median of 5 runs, isolated membership only)");
    const int iterations=500;
    foreach(int n in new[]{500,1000})
    foreach(int d in new[]{0,n/10,n/2,n})
    {
        var online=Enumerable.Range(0,n).Select(i=>new DriverIdentity(i)).ToArray();
        var tracked=Enumerable.Range(0,d).Select(i=>i%10==0?new DriverIdentity(i):online[i]).ToArray();
        int Old(){int count=0;foreach(var p in tracked)if(!online.Contains(p))count++;return count;}
        int New(){int count=0;foreach(var p in VehicleMileageRules.FindDisconnected(online,tracked))count++;return count;}
        int expected=Old();
        if(New()!=expected)throw new Exception("benchmark cleanup mismatch");
        for(int i=0;i<100;i++){Old();New();}
        var oldTime=new List<double>();var newTime=new List<double>();var oldBytes=new List<double>();var newBytes=new List<double>();
        void Measure(Func<int> method,List<double> time,List<double> bytes)
        {
            long startBytes=GC.GetAllocatedBytesForCurrentThread();
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            int checksum=0;
            for(int i=0;i<iterations;i++)checksum+=method();
            double elapsed=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            long allocated=GC.GetAllocatedBytesForCurrentThread()-startBytes;
            if(checksum!=expected*iterations)throw new Exception("benchmark results diverged");
            time.Add(elapsed*1000/iterations);bytes.Add((double)allocated/iterations);
        }
        for(int repeat=0;repeat<5;repeat++)
        {
            if(repeat%2==0){Measure(Old,oldTime,oldBytes);Measure(New,newTime,newBytes);}
            else{Measure(New,newTime,newBytes);Measure(Old,oldTime,oldBytes);}
        }
        oldTime.Sort();newTime.Sort();oldBytes.Sort();newBytes.Sort();
        Console.WriteLine($"{n,7} {d,7} | {oldTime[2],11:F2} {newTime[2],11:F2} | {oldBytes[2],10:F0} {newBytes[2],10:F0}");
    }
}

sealed class DriverIdentity { public int Id {get;} public DriverIdentity(int id)=>Id=id; }
sealed record ValueDriver(int Id);

sealed class ProbeDriver : IEquatable<ProbeDriver> { public static int HashCalls; public int Id {get;} public ProbeDriver(int id)=>Id=id; public bool Equals(ProbeDriver other)=>other is not null&&Id==other.Id; public override bool Equals(object other)=>other is ProbeDriver p&&Equals(p); public override int GetHashCode(){HashCalls++;return Id;} }
