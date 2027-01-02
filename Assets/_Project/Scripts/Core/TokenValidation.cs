using System;

namespace Game.Core
{
    public enum TokenError
    {
        None,
        Empty,
        TooLong,
        InvalidChar
    }

    // Chuẩn hóa và kiểm tra token một lần duy nhất (chỉ ASCII chữ/số, giữ số 0 đầu)
    public static class TokenValidation
    {
        public const int MaxStudentIdLength = 20;
        public const int MaxSeedLength = 16;

        public static TokenError ValidateStudentId(string value) => Validate(value, MaxStudentIdLength);
        public static TokenError ValidateSeed(string value) => Validate(value, MaxSeedLength);

        public static string RequireValidStudentId(string value)
        {
            var err = ValidateStudentId(value);
            if (err != TokenError.None)
                throw new ArgumentException($"INVALID_STUDENT_ID:{err}", nameof(value));
            return value;
        }

        public static string RequireValidSeed(string value)
        {
            var err = ValidateSeed(value);
            if (err != TokenError.None)
                throw new ArgumentException($"INVALID_SEED:{err}", nameof(value));
            return value;
        }

        static TokenError Validate(string value, int maxLen)
        {
            if (string.IsNullOrEmpty(value)) return TokenError.Empty;
            bool allSpace = true;
            for (int i = 0; i < value.Length; i++)
                if (!char.IsWhiteSpace(value[i])) { allSpace = false; break; }
            if (allSpace) return TokenError.Empty;

            if (value.Length > maxLen) return TokenError.TooLong;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool ok = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
                if (!ok) return TokenError.InvalidChar;
            }
            return TokenError.None;
        }
    }
}
