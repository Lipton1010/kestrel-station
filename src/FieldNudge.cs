namespace Kestrel;

internal static class FieldNudge
{
    internal static readonly string[] Hints = [
        "Missing quotation mark or SyntaxError? Look at the start and end of the string. Can you find its matching quotation mark and the closing parenthesis?",
        "NameError? An unquoted name asks Python to look up a value. Check the spelling and where that name first receives a value.",
        "No output? Which instruction in your program actually displays a value? Try one small message first.",
        "Unexpected transmission? Read the name inside the final print call. Trace it back to the line that assigned its value.",
        "The station needs two lines. Predict what each print call sends. Does one line identify you and the other ask for the current date?",
        "The register reader changes its input. What happens if it receives a different number? Trace that value from input() to the output.",
        "A spare fare was issued but never punched. Trace that one record through your first condition. Which branch accepts it?",
        "If only one record appears, check the indentation. Which instruction should run once for each item in the list?",
        "Does a dock slip alone establish a boarding? Try a pair whose boat number differs, then a matching pair with a duplicate.",
        "Try holding the decision fixed while changing the object. Which line should make the new finding different?",
        "Try keeping the object the same while changing only the decision. Which condition selects each ending?"
    ];

    internal static void Show(Form owner, string diagnosis, string code, bool groundInFailure = false)
    {
        string example = code.Length > 280 ? code[..280] + "…" : code;
        string? receipt = groundInFailure ? diagnosis.Split("\n\n", 2)[0] : null;
        string request = (diagnosis.Trim() + "\n\n" + example.TrimEnd()).ReplaceLineEndings(Environment.NewLine);
        using var consultation = new FieldConsultation(Hints, [], request, receipt);
        consultation.ShowDialog(owner);
    }
}
