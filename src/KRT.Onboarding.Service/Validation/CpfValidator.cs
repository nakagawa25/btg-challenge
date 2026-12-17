namespace KRT.Onboarding.Service.Validation;

/// <summary>
/// Validates a Brazilian CPF using its two check digits.
/// </summary>
public static class CpfValidator
{
    public const int Length = 11;

    /// <summary>Removes the formatting characters ("529.982.247-25" becomes "52998224725").</summary>
    public static string Normalize(string? cpf) =>
        cpf is null
            ? string.Empty
            : new string(cpf.Where(character => character is not ('.' or '-') && !char.IsWhiteSpace(character)).ToArray());

    public static bool IsValid(string? cpf)
    {
        var digits = Normalize(cpf);

        if (digits.Length != Length || !digits.All(char.IsAsciiDigit) || HasAllDigitsEqual(digits))
        {
            return false;
        }

        return digits[9] - '0' == CalculateCheckDigit(digits, 9)
            && digits[10] - '0' == CalculateCheckDigit(digits, 10);
    }

    private static bool HasAllDigitsEqual(string digits) => digits.All(digit => digit == digits[0]);

    private static int CalculateCheckDigit(string digits, int length)
    {
        var sum = 0;
        for (var index = 0; index < length; index++)
        {
            sum += (digits[index] - '0') * (length + 1 - index);
        }

        var remainder = sum % Length;
        return remainder < 2 ? 0 : Length - remainder;
    }
}
