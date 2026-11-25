using System;
using System.Linq;

namespace FarAwayHome.Gameplay
{
    internal static class CommlinkIntent
    {
        internal enum Kind { Unknown, Greeting, Mood, ComeHere, Visit, Swim, Race, Beach, Concert, Workout, Club,
            Affection, Intimacy, Photo, PrivatePhoto, FollowUp, Thanks, CheckIn, Cancel, Apology, BedIntimacy, Boundary }

        internal static Kind Read(string message)
        {
            string text = new string((message ?? "").ToLowerInvariant()
                .Select(c => char.IsLetterOrDigit(c) || c == '\'' ? c : ' ').ToArray());
            text = " " + string.Join(" ", text.Split(' ', StringSplitOptions.RemoveEmptyEntries)) + " ";
            bool Any(params string[] phrases) => phrases.Any(phrase => text.Contains(" " + phrase + " "));
            if (Any("no thanks", "maybe later", "never mind", "not now", "cancel")) return Kind.Cancel;
            if (Any("picture","photo","selfie","pic","pics","photos","pictures"))
                return Any("your body","private","nude","naked","intimate","sexy","explicit") ? Kind.PrivatePhoto : Kind.Photo;
            bool intimacy = Any("love","intimate","sex","kiss","closeness","bed","bedroom");
            if (intimacy && Any("not ready","don't want","do not want","don't feel ready","not comfortable","no pressure","just sleep"))
                return Kind.Boundary;
            if (Any("love") && Any("bed","bedroom") &&
                (Any("make","want","let's","wanna","together") ||
                    text.Split(' ',StringSplitOptions.RemoveEmptyEntries).Length <= 5))
                return Kind.BedIntimacy;
            if (Any("make love","making love","sleep together","sex","be intimate")) return Kind.Intimacy;
            if (Any("come here","come to me","come over to me","come find me","join me")) return Kind.ComeHere;
            if (Any("can i visit","can i come over","visit you","come to you")) return Kind.Visit;
            if (Any("concert","shore sessions")) return Kind.Concert;
            if (Any("jet ski","jetski","race at the lake")) return Kind.Race;
            if (Any("swim","swimming","pool")) return Kind.Swim;
            if (Any("beach","shore")) return Kind.Beach;
            if (Any("gym","workout","work out","train together")) return Kind.Workout;
            if (Any("nightclub","dance club","go dancing","club")) return Kind.Club;
            if (Any("miss you","miss your kiss","miss your body","love you","thinking of you","thinking about you","go on a date")) return Kind.Affection;
            if (Any("how are you","how are things","how was your day","how's your day")) return Kind.Mood;
            if (Any("where are you","what are you doing","are you busy","what are you up to")) return Kind.CheckIn;
            if (Any("where","when","yes","sure","okay","ok","sounds good","that works","still on","tonight","later")) return Kind.FollowUp;
            if (Any("thank","thanks","appreciate it")) return Kind.Thanks;
            if (Any("sorry","apologize","my bad")) return Kind.Apology;
            if (Any("hi","hello","hey","good morning","good evening")) return Kind.Greeting;
            return Kind.Unknown;
        }
    }
}
