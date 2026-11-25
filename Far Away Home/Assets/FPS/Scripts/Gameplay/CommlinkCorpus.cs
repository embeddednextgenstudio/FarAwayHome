using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal static class CommlinkCorpus
    {
        sealed class Pair
        {
            public string[] Prompt, Answer;
            public string Reply;
            public int Count;
            public CommlinkIntent.Kind Kind;
        }

        static readonly HashSet<string> Stop = new()
        {
            "i","me","my","you","your","it","its","we","us","our","a","an","the","to","of","for","in","with","on",
            "is","am","are","was","be","can","could","would","should","have","has","do","did","and","but","that",
            "this","there","as","so","just","really","please","darling","sweetheart"
        };
        static Pair[] pairs;

        internal static CommlinkIntent.Kind Match(string text, CommlinkIntent.Kind expected, out string reply)
        {
            reply = null;
            var query = Words(text);
            if (query.Length < 2) return expected;
            if (pairs == null)
            {
                var corpus = Resources.Load<TextAsset>("Commlink/DialogueCorpus");
                pairs = Index(corpus ? corpus.text : "");
            }

            Pair best = null;
            float bestScore = .68f;
            foreach (var pair in pairs)
            {
                if (expected != CommlinkIntent.Kind.Unknown && expected != pair.Kind) continue;
                float score = Mathf.Max(Similarity(query,pair.Prompt), Similarity(query,pair.Answer)*.94f);
                if (score < bestScore || (score == bestScore && best != null && pair.Count <= best.Count)) continue;
                best = pair;
                bestScore = score;
            }
            if (best == null) return expected;
            if (bestScore >= .79f && !best.Reply.EndsWith("?",StringComparison.Ordinal)) reply = best.Reply;
            return best.Kind;
        }

        static Pair[] Index(string text)
        {
            var examples = new List<Pair>();
            foreach (string line in text.Split('\n'))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                var cols = line.TrimEnd('\r').Split('\t');
                if (cols.Length != 5 || !int.TryParse(cols[2],out int count) || count < 1) continue;
                var kind = ClassifyPair(cols[0],cols[3],cols[4]);
                examples.Add(new Pair { Prompt = Words(cols[3]), Answer = Words(cols[4]),
                    Reply = cols[4], Count = count, Kind = kind });
            }
            return examples.ToArray();
        }

        static CommlinkIntent.Kind ClassifyPair(string source,string prompt,string answer)
        {
            var a = CommlinkIntent.Read(prompt);
            var b = CommlinkIntent.Read(answer);
            if (a == CommlinkIntent.Kind.Boundary || b == CommlinkIntent.Kind.Boundary)
                return CommlinkIntent.Kind.Boundary;
            if (a == CommlinkIntent.Kind.Intimacy || a == CommlinkIntent.Kind.BedIntimacy ||
                b == CommlinkIntent.Kind.Intimacy || b == CommlinkIntent.Kind.BedIntimacy)
                return CommlinkIntent.Kind.Intimacy;
            if (a is CommlinkIntent.Kind.Apology or CommlinkIntent.Kind.Thanks or CommlinkIntent.Kind.Mood)
                return a;
            return source == "intimacy" ? CommlinkIntent.Kind.Intimacy : CommlinkIntent.Kind.Affection;
        }

        static string[] Words(string line)
        {
            string clean = new string((line ?? "").ToLowerInvariant().Select(c => char.IsLetter(c) ? c : ' ').ToArray());
            return clean.Split(' ',StringSplitOptions.RemoveEmptyEntries)
                .Select(w => w switch
                {
                    "kisses" or "kissing" => "kiss",
                    "cuddle" or "cuddling" or "cuddles" => "embrace",
                    "missing" or "missed" => "miss",
                    "held" or "holding" => "hold",
                    _ => w
                })
                .Where(w => w.Length > 1 && !Stop.Contains(w)).Distinct().ToArray();
        }

        static float Similarity(string[] query,string[] example)
        {
            int matches = 0;
            foreach (string word in query) if (Array.IndexOf(example,word) >= 0) matches++;
            if (matches < 2) return 0f;
            return 2f * matches / (query.Length + example.Length);
        }
    }
}
