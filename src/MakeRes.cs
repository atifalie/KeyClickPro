// Packs all KeyClick sound packs into packs.resources for embedding
using System;
using System.Collections.Generic;
using System.IO;
using System.Resources;

class MakeRes {
    static int Main(string[] args) {
        string soundsDir = args.Length > 0 ? args[0] : @"C:\Program Files\KeyClick\sounds";
        string outPath = args.Length > 1 ? args[1] : "packs.resources";

        if (!Directory.Exists(soundsDir)) {
            Console.WriteLine("ERROR: sounds folder not found: " + soundsDir);
            return 1;
        }

        int packCount = 0, fileCount = 0;
        List<string> skipped = new List<string>();

        using (ResourceWriter rw = new ResourceWriter(outPath)) {
            foreach (string dir in Directory.GetDirectories(soundsDir)) {
                string packName = Path.GetFileName(dir);
                string cfgPath = Path.Combine(dir, "config.json");
                if (!File.Exists(cfgPath)) {
                    skipped.Add(packName);
                    continue;
                }
                foreach (string f in Directory.GetFiles(dir)) {
                    string fn = Path.GetFileName(f);
                    if (fn.Equals("config.json", StringComparison.OrdinalIgnoreCase) || fn.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) {
                        rw.AddResource("packs/" + packName + "/" + fn, File.ReadAllBytes(f));
                        fileCount++;
                    }
                }
                packCount++;
                Console.WriteLine("PACK: " + packName);
            }
        }
        Console.WriteLine("Packs: " + packCount + ", files: " + fileCount);
        if (skipped.Count > 0) Console.WriteLine("Skipped (no config.json): " + string.Join(", ", skipped.ToArray()));
        Console.WriteLine("DONE -> " + Path.GetFullPath(outPath));
        return 0;
    }
}
