using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class StudioClone {
    internal static string ModelsDirectory {
        get {
            string folder=ReadPreference("models-directory");
            return Directory.Exists(folder)?folder:Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\..\AI\models"));
        }
    }

    internal static bool HasWhisperFiles(string folder) {
        return new[]{"model.bin","tokenizer.json","config.json","vocabulary.txt"}.All(name=>{
            try {using(var file=File.OpenRead(Path.Combine(folder,name)))return file.ReadByte()!=-1;}
            catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
        });
    }

}
