using System;
using UnityEngine;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine.Windows.Speech;
#endif

namespace FarAwayHome.Gameplay
{
    internal sealed class VoiceDictation : IDisposable
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        DictationRecognizer recognizer;
#endif
        internal string Transcript { get; private set; }
        internal string Error { get; private set; }
        internal bool Finished { get; private set; }

        internal bool Start()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                if (PhraseRecognitionSystem.Status == SpeechSystemStatus.Running)
                {
                    Error = "Another speech feature is using the microphone.";
                    return false;
                }
                recognizer = new DictationRecognizer(ConfidenceLevel.Low);
                recognizer.InitialSilenceTimeoutSeconds = 9f;
                recognizer.AutoSilenceTimeoutSeconds = 2.5f;
                recognizer.DictationResult += OnResult;
                recognizer.DictationError += OnError;
                recognizer.DictationComplete += OnComplete;
                recognizer.Start();
                return Error == null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Far Away Home dictation could not start (0x{exception.HResult:X8}).");
                Error = "Speech recognition could not start. Check Windows microphone and speech settings.";
                return false;
            }
#else
            Error = "Microphone speech recognition is available on the Windows build.";
            return false;
#endif
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        void OnResult(string words, ConfidenceLevel confidence)
        {
            if (confidence == ConfidenceLevel.Rejected || string.IsNullOrWhiteSpace(words)) return;
            Transcript = string.IsNullOrEmpty(Transcript) ? words.Trim() : Transcript + " " + words.Trim();
            if (Transcript.Length > 240) Transcript = Transcript.Substring(0,240);
        }

        void OnError(string detail, int code)
        {
            Debug.LogWarning($"Far Away Home dictation failed (0x{code:X8}).");
            Error = code == unchecked((int)0x80045509)
                ? "Enable Online speech recognition in Windows Settings to use dictation."
                : "Windows speech recognition is unavailable. Check your microphone and connection.";
            Finished = true;
        }

        void OnComplete(DictationCompletionCause cause)
        {
            if (cause != DictationCompletionCause.Complete && cause != DictationCompletionCause.TimeoutExceeded &&
                string.IsNullOrEmpty(Transcript) && Error == null)
                Error = "Speech recognition ended before it received a message.";
            Finished = true;
        }
#endif

        public void Dispose()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (recognizer == null) return;
            recognizer.DictationResult -= OnResult;
            recognizer.DictationError -= OnError;
            recognizer.DictationComplete -= OnComplete;
            if (recognizer.Status == SpeechSystemStatus.Running) recognizer.Stop();
            recognizer.Dispose();
            recognizer = null;
#endif
        }
    }
}
