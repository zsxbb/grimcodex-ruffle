using System;
using System.Windows.Forms;

namespace Grimoire.Tools.FlashBridge
{
    public interface IFlashBridge : IDisposable
    {
        string EngineName { get; }
        bool IsReady { get; }

        /// <summary>
        /// Fired when ActionScript calls ExternalInterface.call(name, ...args).
        /// Return a non-null string if the call expects a synchronous return value (e.g. modifyServers).
        /// </summary>
        event Func<string, object[], string> ExternalCallReceived;

        /// <summary>
        /// Fired asynchronously on a background thread when an eligible display-only SWF text field
        /// misses the engine's in-memory text override store (ctx: 0 = Ui, 1 = ChatLog, 2 = ProperNoun).
        /// </summary>
        event Action<string, int> TextOverrideMiss;

        void LoadSwf(string swfPath, Control hostContainer);
        string CallFunctionXml(string xmlRequest);
        string CallFunction(string functionName, params object[] args);
        string CallFunctionJson(string functionName, params object[] args);
        void CallFunctionFireAndForget(string functionName, params object[] args);
        void SetQuality(string quality);
        void SetLowResourceMode(bool enabled);
        void SetMinimized(bool minimized);
        void FreeMemory(bool thorough = true);
        void Resize(int width, int height);

        /// <summary>
        /// Generic display-only SWF EditText override controls (used by localization/UI plugins).
        /// </summary>
        void SetTextOverrideEnabled(bool enabled);
        void LoadTextOverrides(string payloadJson, bool clearExisting);
        void ClearTextOverrides();
    }
}
