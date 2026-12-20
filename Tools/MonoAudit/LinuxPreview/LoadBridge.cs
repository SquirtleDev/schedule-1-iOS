// Compiled into a private plugin so the precompiled game need not reference Assembly-CSharp.
using System;
using System.Diagnostics;
using System.Collections;
public static class LoadBridge
{
    public static Func<object,object> Start, Finish;
    public static Action<string> Phase;
    public static Action Interrupted;
    public static Func<int> ProbeFormat;
    public static int ReflectionFormat() => ProbeFormat?.Invoke() ?? 48;
    // Keep Unity yield instructions intact. Let the original exception propagate,
    // but do not strand the temporary profile if MoveNext fails or is disposed.
    public static IEnumerator Guard(IEnumerator routine)
    {
        try
        {
            while(routine.MoveNext()) yield return routine.Current;
        }
        finally
        {
            try { (routine as IDisposable)?.Dispose(); }
            finally { if(Busy) Interrupted?.Invoke(); }
        }
    }
    public static bool BagPrompt, Busy;
    public static int Requests;
    static long deadline;
    static bool npc,world;
    public static object Begin(object delay)
    {
        Requests=0;
        npc=world=BagPrompt=false;
        return Start==null ? delay : Start(delay);
    }
    public static object Ready(object delay) => Finish==null ? delay : Finish(delay);
    public static void Cleaned() => Phase?.Invoke("after registry cleanup");
    public static void Player() => Phase?.Invoke("local player spawned");
    public static void Request(object loader)
    {
        Requests++;
        if(loader==null || (npc && world)) return;
        var name=loader.GetType().Name;
        if(!npc && name.IndexOf("NPC",StringComparison.OrdinalIgnoreCase)>=0)
        { npc=true; Phase?.Invoke("NPC data "+name); }
        if(!world && (name.Contains("Property") || name.Contains("Object") || name.Contains("Buildable")))
        { world=true; Phase?.Invoke("world data "+name); }
    }
    // Preserve the original ceiling. Always admit the first job, even on a slow frame.
    public static int Limit(int count)
    {
        if(Start==null) return 50;
        long now=Stopwatch.GetTimestamp();
        if(count==0) deadline=now+Stopwatch.Frequency/200;
        return now<deadline ? 50 : 0;
    }
}
