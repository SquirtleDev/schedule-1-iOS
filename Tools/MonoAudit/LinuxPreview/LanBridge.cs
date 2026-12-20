// The private plugin cannot reference Assembly-CSharp. Keep the offline defaults
// when no LAN session is active, including the original editor localhost path.
using System;
public static class LanBridge
{
    public static bool Host, Guest, Lost;
    public static bool ExitAllowed(bool normal) => normal || (Guest && Lost);
    public static bool SkipSaveRequest(bool server) => server || (Guest && Lost);
    public static string Address, Id;
    public static Func<int> Admission;
    public static Func<object,string> OwnerId;
    public static Action PrepareHost;
    public static bool UseTugboat(bool editor)
    {
        if(Host) PrepareHost();
        return Host || editor;
    }
    public static bool LocalRoute(string target,string local) =>
        Guest ? target==Address : target==local;
    public static string Endpoint() => Guest ? Address : "localhost";
    public static int Result(int original) => Guest ? Admission() : original;
    public static string PlayerId() => Host || Guest ? Id : "0";
    public static string BoundCode(object player,string original) => Host ? OwnerId(player) : original;
    public static bool BoundHost(object player,bool original) => Host ? OwnerId(player)==Id : original;
    public static bool CanSave() => !Guest;
    public static bool AllowTarget(string target) => Guest ? target==Address : target=="localhost";
}
