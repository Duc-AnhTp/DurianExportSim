using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core;

public static class CoreContractTests
{
    public static int Run(Action<string, bool> check, Action<string, Action> checkThrowsArg, Action<string, Action> checkThrowsFmt, Action<string, Action> checkThrowsAny)
    {
        int before = 0;

        // --- Task 1: TokenValidation (Audit #1) ---
        check("Token_PreserveLeadingZeros",
            TokenValidation.RequireValidStudentId("001") == "001" &&
            TokenValidation.RequireValidSeed("001") == "001");
        check("Token_LeadingZerosDistinctInRng",
            new GameSession("SV1", "001").Seed != new GameSession("SV1", "1").Seed);
        check("Token_RejectEmpty",
            TokenValidation.ValidateStudentId("") == TokenError.Empty &&
            TokenValidation.ValidateSeed("   ") == TokenError.Empty);
        check("Token_RejectTooLong",
            TokenValidation.ValidateStudentId(new string('A', 21)) == TokenError.TooLong &&
            TokenValidation.ValidateSeed(new string('1', 17)) == TokenError.TooLong);
        check("Token_AcceptExactMaxLength",
            TokenValidation.ValidateStudentId(new string('A', 20)) == TokenError.None &&
            TokenValidation.ValidateSeed(new string('9', 16)) == TokenError.None);

        var badTokens = new[] { "- 0", "SV-01", "SV|01", "SV 01", "SV\n01", "SV\r01", "<color=red>", "SV01\0", "Nguyễn" };
        for (int i = 0; i < badTokens.Length; i++)
            check($"Token_RejectInvalid_{i}", TokenValidation.ValidateStudentId(badTokens[i]) == TokenError.InvalidChar);

        checkThrowsArg("Session_RejectBadSeed", () => new GameSession("SV001", "- 0"));
        checkThrowsArg("Session_RejectDashId", () => new GameSession("SV-01", "1"));
        checkThrowsArg("Session_RejectEmptyId", () => new GameSession("", "1"));

        return before;
    }
}
