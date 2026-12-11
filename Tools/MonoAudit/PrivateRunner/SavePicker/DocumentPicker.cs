using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PrivateIOS
{
    public static class DocumentPicker
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void Completion(int result, IntPtr path);

        [DllImport("__Internal", CallingConvention = CallingConvention.Cdecl)]
        private static extern int ScheduleDocumentPicker(
            [MarshalAs(UnmanagedType.LPUTF8Str)] string exportPath, Completion completion);

        private static readonly Completion NativeCompletion = NativeCompleted;
        private static Action<string> import;
        private static string exportDirectory;
        private static bool pending;

        public static void ImportZip(Action<string> receive)
        {
            if (receive == null)
                throw new ArgumentNullException(nameof(receive));
            if (!Reserve())
                return;
            import = receive;
            Present(null);
        }

        public static void ExportZip(string source, string name, Action<string, string> writeZip)
        {
            if (!Reserve())
                return;
            try
            {
                var directory = Path.Combine(Application.temporaryCachePath, "Save-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(directory);
                exportDirectory = directory;
                var zip = Path.Combine(directory, Path.GetFileName(name) + ".zip");
                writeZip(source, zip);
                Present(zip);
            }
            catch (Exception error)
            {
                Complete(-1, null);
                Debug.LogException(error);
            }
        }

        private static bool Reserve()
        {
            if (Application.platform != RuntimePlatform.IPhonePlayer)
            {
                Debug.LogError("The iOS save picker requires an iPhoneOS player.");
                return false;
            }
            if (pending)
                return false;
            pending = true;
            return true;
        }

        private static void Present(string exportPath)
        {
            try
            {
                if (ScheduleDocumentPicker(exportPath, NativeCompletion) != 1)
                    Complete(-1, null);
            }
            catch (Exception error)
            {
                Complete(-1, null);
                Debug.LogException(error);
            }
        }

        [AOT.MonoPInvokeCallback(typeof(Completion))]
        private static void NativeCompleted(int result, IntPtr path)
        {
            Complete(result, Marshal.PtrToStringUTF8(path));
        }

        private static void Complete(int result, string path)
        {
            if (!pending)
                return;
            var receive = import;
            var directory = exportDirectory;
            import = null;
            exportDirectory = null;
            try
            {
                if (result < 0)
                    Debug.LogError("iOS could not complete the save file picker.");
                if (result == 1 && receive != null && !string.IsNullOrEmpty(path) &&
                    (!(receive.Target is UnityEngine.Object target) || target))
                    receive(path);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
            finally
            {
                pending = false;
                try
                {
                    if (directory != null)
                        Directory.Delete(directory, true);
                }
                catch (IOException error)
                {
                    Debug.LogException(error);
                }
                catch (UnauthorizedAccessException error)
                {
                    Debug.LogException(error);
                }
            }
        }
    }
}
