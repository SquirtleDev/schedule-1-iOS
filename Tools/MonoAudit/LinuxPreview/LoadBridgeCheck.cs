// Run separately with the private bridge under Mono. Do not stage in Assets.
using System;
using System.Collections;
using System.Threading;

static class LoadBridgeCheck
{
    static IEnumerator Steps(bool fail)
    {
        yield return 7;
        if(fail) throw new InvalidOperationException("test failure");
        LoadBridge.Busy=false;
    }
    static void Check(bool success)
    {
        if(!success) throw new Exception("Load bridge regression");
    }
    static void Main()
    {
        int restores=0;
        LoadBridge.Interrupted=()=>{ restores++; LoadBridge.Busy=false; };
        for(int i=0;i<3;i++)
        {
            LoadBridge.Busy=true;
            var iter=LoadBridge.Guard(Steps(i==1));
            Check(iter.MoveNext() && (int)iter.Current==7);
            if(i==0) Check(!iter.MoveNext());
            if(i==1)
            {
                try { iter.MoveNext(); throw new Exception("lost exception"); }
                catch(InvalidOperationException e) { Check(e.Message=="test failure"); }
            }
            ((IDisposable)iter).Dispose();
            Check(!LoadBridge.Busy && restores==i);
        }
        LoadBridge.Start=d=>d;
        Check(LoadBridge.Limit(0)==50);
        Thread.Sleep(20);
        Check(LoadBridge.Limit(1)==0 && LoadBridge.Limit(0)==50);
        Console.WriteLine("Passed normal, failed and disposed routines and batch deadline");
    }
}
