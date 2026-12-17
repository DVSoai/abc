using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Speech.Synthesis;
using System.Threading.Tasks;

class VoiceJob {
    public string Text, Voice, Path, Status = "Đang chờ";
    public string Engine = "windows";
    public int Rate;
    internal VoiceTuning Tuning;
    internal SpeechCue[] Cues;
    internal string Service;
    internal bool ReplaceConfirmed;
    internal IProgress<string> Progress;
    internal bool RandomVoice;
    internal string ImportedAudio;
    internal string ReferenceAudio;
    public override string ToString() { return Status + "   ·   " + System.IO.Path.GetFileName(Path) + "   ·   " + Voice; }
}

