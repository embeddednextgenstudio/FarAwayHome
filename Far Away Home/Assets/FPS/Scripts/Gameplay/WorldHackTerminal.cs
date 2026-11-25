using System;
using System.Collections.Generic;
using System.Linq;

namespace FarAwayHome.Gameplay
{
    internal sealed class WorldHackTerminal
    {
        internal enum Device { ServiceCache, Computer, PatrolBot, Drone, Cyborg }
        const string Intel = "/data/intel.txt";
        const string Log = "/var/log/events.log";
        const string Config = "/etc/device.conf";
        readonly Dictionary<string, string> files;
        readonly string[] folders = { "/", "/data", "/etc", "/var", "/var/log" };
        readonly List<string> output = new();
        string directory = "/";
        bool readIntel;
        internal bool Recovered { get; private set; }
        internal string Prompt => $"guest@device:{directory}$";
        internal string Output => string.Join("\n", output);
        internal static readonly string[] Suggested =
        {
            "help", "ls /", "ls /data", "cat /etc/device.conf", "cat /var/log/events.log",
            "grep relay /var/log/events.log", "cat /data/intel.txt", "recover /data/intel.txt"
        };

        internal WorldHackTerminal(Device device, bool recovered)
        {
            Recovered = recovered;
            string intel = device switch
            {
                Device.Computer => "Workstation shift notes\nRelay: Helix observatory\nA survey shift spotted unidentified craft over the north approach. The manual report remains in local storage.",
                Device.PatrolBot => "Patrol diagnostics\nRelay: precinct dispatch\nRoute: market perimeter → transit stop\nEscalation: wait for an authenticated dispatch order.",
                Device.Drone => "Recon flight record\nRelay: Earth carrier ECHO\nLast surveyed: Helix shoreline and north approach\nA missing uplink forced the drone to cache its report.",
                Device.Cyborg => "Recovered command orders\nRelay: Earth carrier ECHO\nPod crews are using abandoned survey beacons to coordinate the next landing.",
                _ => "Maintenance cache manifest\nRelay: Colony logistics\nContents: first-aid pack and local credits\nExport the manifest to release the cache lock."
            };
            files = new Dictionary<string, string>
            {
                [Config] = $"device={device}\nmode=maintenance\nfilesystem=read-only",
                [Log] = "boot: recovery shell online\nrelay: last connection archived\naudit: export located in /data/intel.txt",
                [Intel] = intel
            };
            Print("Maintenance shell online. Type help or select a command.");
        }

        internal void Run(string command)
        {
            command = command?.Trim();
            if (string.IsNullOrEmpty(command)) return;
            Print(Prompt + " " + command);
            var tokens = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string argument = tokens.Length > 1 ? tokens[^1] : null;
            string path = Resolve(argument);
            switch (tokens[0])
            {
                case "help": Print("help   pwd   ls [path]   cd <path>\ncat <file>   head <file>   tail <file>\ngrep <text> <file>   recover <file>   clear"); break;
                case "pwd": Print(directory); break;
                case "ls":
                    if (files.ContainsKey(path)) { Print(path.Split('/')[^1]); break; }
                    if (!folders.Contains(path)) { Print("ls: directory not found"); break; }
                    string prefix = path == "/" ? "/" : path + "/";
                    Print(string.Join("  ", folders.Concat(files.Keys).Where(x => x.StartsWith(prefix, StringComparison.Ordinal) &&
                        x.Length > prefix.Length && !x.Substring(prefix.Length).Contains('/'))
                        .OrderBy(x => x, StringComparer.Ordinal).Select(x => x.Substring(prefix.Length) + (folders.Contains(x) ? "/" : ""))));
                    break;
                case "cd":
                    if (argument == null) path = "/";
                    if (folders.Contains(path)) directory = path;
                    else Print("cd: directory not found");
                    break;
                case "cat":
                case "head":
                case "tail":
                case "grep":
                    if (argument == null || !files.TryGetValue(path, out var text)) { Print(tokens[0] + ": file not found"); break; }
                    if (tokens[0] == "cat") { Print(text); readIntel |= path == Intel; }
                    else if (tokens[0] == "head") Print(string.Join("\n", text.Split('\n').Take(2)));
                    else if (tokens[0] == "tail") Print(string.Join("\n", text.Split('\n').TakeLast(2)));
                    else if (tokens.Length < 3) Print("Usage: grep <text> <file>");
                    else
                    {
                        string query = string.Join(" ", tokens.Skip(1).Take(tokens.Length - 2)).Trim('"', '\'');
                        var matches = text.Split('\n').Where(line => line.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
                        Print(matches.Length == 0 ? "No matching lines." : string.Join("\n", matches));
                    }
                    break;
                case "recover":
                    if (path != Intel) Print("No recoverable archive at that path.");
                    else if (Recovered) Print("Archive already recovered.");
                    else if (!readIntel) Print("Inspect the archive with cat before recovering it.");
                    else { Recovered = true; Print("Archive copied. Recovery complete."); }
                    break;
                case "clear": output.Clear(); break;
                default: Print("Unknown command. Type help for available commands."); break;
            }
        }

        string Resolve(string path)
        {
            if (string.IsNullOrEmpty(path)) return directory;
            var segments = new List<string>();
            if (!path.StartsWith("/")) segments.AddRange(directory.Split('/', StringSplitOptions.RemoveEmptyEntries));
            foreach (string segment in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                if (segment == ".") continue;
                if (segment == "..") { if (segments.Count > 0) segments.RemoveAt(segments.Count - 1); }
                else segments.Add(segment);
            }
            return "/" + string.Join("/", segments);
        }

        void Print(string line)
        {
            output.Add(line);
            if (output.Count > 24) output.RemoveAt(0);
        }
    }
}
