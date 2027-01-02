using System;
using Game.Core;

namespace Game.UI
{
    // A mode label is a declaration by the player, not proof of identity.
    public static class ReplayLabel
    {
        const string Practice = "PRACTICE|";
        const string Graded = "GRADED|";

        public static string Encode(GameSession session, bool graded) =>
            (graded ? Graded : Practice) + session.ReplayCode();

        public static ReplayVerificationResult Verify(string code, string id, string seed, out string mode)
        {
            if (code != null && code.StartsWith(Practice, StringComparison.Ordinal))
            {
                mode = "PRACTICE";
                return new ReplayVerificationResult(false, "PRACTICE_ONLY", "Practice run cannot be submitted.", null, null);
            }
            bool graded = code != null && code.StartsWith(Graded, StringComparison.Ordinal);
            mode = graded ? "GRADED" : "UNKNOWN";
            return ReplayCodec.VerifySubmission(graded ? code.Substring(Graded.Length) : code, id, seed);
        }
    }
}
