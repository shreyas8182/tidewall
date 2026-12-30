using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Tidewall.Game
{
    /// <summary>The page's own address, and copying a link to the clipboard. The browser copies in the background, so the result is polled.</summary>
    public static class ShareLink
    {
        public enum CopyState { Waiting, Copied, Failed }

        private const string AddressKey = "tidewall.address";
        public const string PublicAddress = "https://shreyas8182.github.io/tidewall/";

        private static CopyState copyState = CopyState.Waiting;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern IntPtr ShareLinkAddress();
        [DllImport("__Internal")] private static extern void ShareLinkCopy(string text);
        [DllImport("__Internal")] private static extern int ShareLinkCopyState();
#endif

        /// <summary>The page the game is running on. In the editor: SessionState key "tidewall.address", or the public address above if that is empty.</summary>
        public static string Address()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return Marshal.PtrToStringUTF8(ShareLinkAddress());
#elif UNITY_EDITOR
            var saved = EditorSessionAddress();
            return string.IsNullOrEmpty(saved) ? PublicAddress : saved;
#else
            return PublicAddress;
#endif
        }

        /// <summary>Starts copying text to the clipboard. Call State() to learn how it went.</summary>
        public static void Copy(string text)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            copyState = CopyState.Waiting;
            ShareLinkCopy(text);
#else
            GUIUtility.systemCopyBuffer = text;
            copyState = CopyState.Copied;
#endif
        }

        /// <summary>Waiting while the browser decides, then Copied or Failed.</summary>
        public static CopyState State()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            copyState = (CopyState)ShareLinkCopyState();
#endif
            return copyState;
        }

#if UNITY_EDITOR
        /// <summary>Read through reflection, so this assembly (which also builds into the player) need not reference UnityEditor.</summary>
        private static string EditorSessionAddress()
        {
            var type = Type.GetType("UnityEditor.SessionState,UnityEditor");
            var method = type?.GetMethod("GetString", new[] { typeof(string), typeof(string) });
            return method?.Invoke(null, new object[] { AddressKey, "" }) as string;
        }
#endif
    }
}
