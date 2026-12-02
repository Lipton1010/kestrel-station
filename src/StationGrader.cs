using System.Text;
using System.Text.Json;

namespace Kestrel;

internal enum TaskContractKind { OutputOnly, RequiresTechnique, RequiresType, RequiresTechniqueAndType }
public enum GradeOutcomeKind { None, Passed, PythonError, RequirementNotMet, CheckerFailure }
// v2 (Cases 02–04): optional init-only fields extend the r13 contract without changing existing call sites.
internal sealed record StationCase(string Label, string Expected, bool? Input = null)
{
    /// <summary>Lines supplied to input(), in order. Empty = stdin closed (input() raises EOFError, learner-facing).</summary>
    public string[] Stdin { get; init; } = [];
    /// <summary>Variable name → Python literal source (e.g. "12", "'62'", "[1, 2]"). Pre-seeded and replaces any top-level Assign/AnnAssign of that name.</summary>
    public IReadOnlyDictionary<string, string> Inject { get; init; } = new Dictionary<string, string>();
    /// <summary>Environment variables visible to the learner's script (os.environ) for this case only.</summary>
    public IReadOnlyDictionary<string, string> Env { get; init; } = new Dictionary<string, string>();
    /// <summary>Python run after the learner's script in the same scope (e.g. "print(match_slips(['62'], ['62']))").
    /// When non-empty, ONLY stdout produced by After is compared with Expected.</summary>
    public string After { get; init; } = "";
}
internal sealed record GraderContract(string ExerciseId, string Title, string StatedGoal, string StatedRequirement,
    TaskContractKind Kind, StationCase[] Cases, bool RequireNotOperator = false, string RequireVariableName = "", bool RequireBoolType = false)
{
    /// <summary>AST technique tokens required (see <see cref="Technique"/>). Each must be restated in StatedRequirement.</summary>
    public string[] Techniques { get; init; } = [];
    /// <summary>Python type name every single-argument print must produce (e.g. "bool", "int"); "" = no type requirement.
    /// RequireBoolType == true is equivalent to "bool".</summary>
    public string RequireType { get; init; } = "";

    internal static GraderContract Relay(string id, string title, string goal, string name) => new(id, title, goal,
        $"Use not with {name} and print the resulting Boolean (bool). Tested automatically under both {name} = True and {name} = False.",
        TaskContractKind.RequiresTechniqueAndType, [new($"{name} = True", "False", true), new($"{name} = False", "True", false)], true, name, true);
}
internal sealed record StateReading(string Label, string Expected, string Actual, bool Passed)
{
    /// <summary>Python type name of the printed value when it differs from the required type (r13 Note B), else "".</summary>
    public string ActualType { get; init; } = "";
}

/// <summary>AST technique tokens for GraderContract.Techniques (implemented by the grader harness).</summary>
internal static class Technique
{
    public const string IntCall = "int-call", StrCall = "str-call", Comparison = "comparison", And = "and", Or = "or", Not = "not",
        IfElifElse = "if-elif-else", FString = "fstring", While = "while", For = "for", ListIndex = "list-index", Slice = "slice",
        Append = "append", DefReturn = "def-return", TupleUnpack = "tuple-unpack", Dict = "dict", DictGet = "dict-get", Set = "set",
        Split = "split", Strip = "strip", ListComp = "listcomp", ExceptValueError = "except:ValueError", ExceptKeyError = "except:KeyError",
        NoBareExcept = "no-bare-except", ImportJson = "import:json", ImportOs = "import:os", ClassInit = "class-init", Method = "method";
}
internal sealed record GradeOutcome(GradeOutcomeKind Kind, string PlainEnglishNudge, List<StateReading> Readings,
    string ErrorType = "", string ErrorMessage = "", int? LearnerLine = null, string Traceback = "",
    string ActualOutput = "", string ExpectedSummary = "", string UnmetRequirement = "")
{
    internal int? ExitCode => Kind switch { GradeOutcomeKind.PythonError => 1, GradeOutcomeKind.CheckerFailure => null, _ => 0 };
}

internal static class StationGrader
{
    internal const string CheckerCoaching = "Nothing counted against you — your streak is unchanged.";
    internal static (string Verdict, string Coaching) DisplayFailure(GradeOutcome grade)
    {
        if (grade.Kind == GradeOutcomeKind.CheckerFailure) return (Incomplete, CheckerCoaching);
        if (grade.Kind == GradeOutcomeKind.PythonError)
        {
            var header = (grade.LearnerLine is int n ? $"Line {n} · " : "") + grade.ErrorType + ": " + grade.ErrorMessage.TrimEnd('.');
            string coaching = grade.PlainEnglishNudge;
            if (coaching.StartsWith(header, StringComparison.Ordinal)) coaching = coaching[header.Length..].TrimStart('.', ' ');
            int end = coaching.IndexOf('?');
            if (coaching.StartsWith("Did you mean: ", StringComparison.Ordinal) && end >= 0)
            {
                header += ". " + coaching[..(end + 1)];
                coaching = coaching[(end + 1)..].TrimStart();
            }
            return (header, coaching);
        }
        if (grade.PlainEnglishNudge.StartsWith("The output text matched", StringComparison.Ordinal))
            return ("✗ Output text matched — stated requirement not met", grade.PlainEnglishNudge);
        int start = grade.PlainEnglishNudge.LastIndexOf("Read ", StringComparison.Ordinal);
        return ($"✗ Check: {grade.Readings.Count(r => r.Passed)} of {grade.Readings.Count} states matched",
            start < 0 ? grade.PlainEnglishNudge : grade.PlainEnglishNudge[start..]);
    }
    /// <summary>Pure-ASCII aligned readout table (STATE | EXPECTED | RECEIVED | RESULT) for any contract; grade == null renders
    /// "Awaiting test" rows. RECEIVED shows "-- (no output)" for empty stdout and a type tag such as "False" (str) on type mismatch.
    /// Unicode glyphs may appear only after the final column. Implemented by the grader track (Sol).</summary>
    internal static string Readout(GraderContract contract, GradeOutcome? grade) =>
        string.Join("\n", contract.Cases.Select((c, i) => $"{c.Label} | {c.Expected} | " +
            (grade == null || i >= grade.Readings.Count ? "Awaiting test" : grade.Readings[i].Actual)));
    internal static bool InjectFailureForTest { get; set; }
    internal const string Incomplete = "The check did not complete — your draft is preserved. Try running again.";
    internal static string CaseHint(string name) => $"Python is case-sensitive. The built-in Boolean values are True and False. Lowercase '{name}' is read as a variable name, and no variable by that name exists here.";
    private sealed record Receipt(bool Technique, bool Bool, string ErrorType, string Message, int? Line, string Trace);
    private const string Harness = """
import ast, base64, builtins, json, linecache, sys, traceback
src = base64.b64decode(source64).decode('utf8')
filename = 'radio_script.py'
linecache.cache[filename] = (len(src), None, src.splitlines(True), filename)
scope = {'__name__': '__main__'}
types = []
original_print = builtins.print
def capture(*args, **kwargs):
    if kwargs.get('file') in (None, sys.stdout):
        types.append(len(args) == 1 and type(args[0]) is bool)
    original_print(*args, **kwargs)
builtins.print = capture
receipt = dict(Technique=False, Bool=False, ErrorType='', Message='', Line=None, Trace='')
try:
    tree = ast.parse(src, filename)
    nodes = list(ast.walk(tree))
    def reads(node):
        return any(isinstance(n, ast.Name) and isinstance(n.ctx, ast.Load) and n.id == name for n in ast.walk(node))
    if need_not:
        # Observe execution at the original source location, including inside functions.
        probe_name = '_kestrel_not_' + marker
        def observed(value):
            receipt['Technique'] = True
            return value
        scope[probe_name] = observed
        class ObserveNot(ast.NodeTransformer):
            def visit_UnaryOp(self, node):
                qualifying = isinstance(node.op, ast.Not) and (not name or reads(node.operand))
                self.generic_visit(node)
                if qualifying:
                    call = ast.Call(func=ast.Name(id=probe_name, ctx=ast.Load()), args=[node], keywords=[])
                    return ast.copy_location(call, node)
                return node
        tree = ast.fix_missing_locations(ObserveNot().visit(tree))
    else:
        receipt['Technique'] = not name or reads(tree)
    if name and state is not None:
        scope[name] = state
        for stmt in tree.body:
            targets = stmt.targets if isinstance(stmt, ast.Assign) else [stmt.target] if isinstance(stmt, ast.AnnAssign) else []
            if any(isinstance(target, ast.Name) and target.id == name for target in targets):
                stmt.value = ast.copy_location(ast.Constant(state), stmt)
    exec(compile(tree, filename, 'exec'), scope)
    receipt['Bool'] = bool(types) and all(types)
except BaseException as e:
    tb = e.__traceback__.tb_next
    if isinstance(e, SyntaxError): tb = None
    frames = traceback.extract_tb(tb)
    line = next((f.lineno for f in reversed(frames) if f.filename == filename), None)
    receipt.update(ErrorType=type(e).__name__, Message=str(e), Line=getattr(e,'lineno',None) or line,
                   Trace=''.join(traceback.format_exception(type(e), e, tb)))
original_print(marker + json.dumps(receipt), file=sys.stderr)
""";

    internal static async Task<GradeOutcome> CheckAsync(RadioRunner runner, GraderContract contract, string source)
    {
        List<StateReading> readings = [];
        GradeOutcome IncompleteRun() => new(GradeOutcomeKind.CheckerFailure, Incomplete, readings);
        if (InjectFailureForTest || Environment.GetEnvironmentVariable("KESTREL_SIMULATE_CHECKER_FAILURE") == "1") return IncompleteRun();
        string requirement = "", problem = "", expected = string.Join(", ", contract.Cases.Select(c => $"{c.Label} → {c.Expected}"));
        GradeOutcome? error = null;
        foreach (var test in contract.Cases)
        {
            string marker = Guid.NewGuid().ToString("N");
            string header = $"source64 = '{Convert.ToBase64String(Encoding.UTF8.GetBytes(source))}'\n" +
                $"name = {JsonSerializer.Serialize(contract.RequireVariableName)}\nstate = {test.Input?.ToString() ?? "None"}\n" +
                $"need_not = {contract.RequireNotOperator}\nmarker = '{marker}'\n";
            var running = runner.RunAsync(header + Harness, _ => { }, closeInput: true);
            RunResult run;
            try { run = await running.WaitAsync(TimeSpan.FromSeconds(8)); }
            catch (TimeoutException)
            {
                runner.Stop();
                await running;
                return new(GradeOutcomeKind.PythonError, "Your program did not finish within 8 seconds — check for a loop that never ends or an input() call the checker cannot answer.", readings, "TimeoutError", "Execution timed out after 8 seconds");
            }
            int start = run.Error.LastIndexOf(marker, StringComparison.Ordinal);
            if (!run.Success || start < 0) return IncompleteRun();
            Receipt? receipt;
            try { receipt = JsonSerializer.Deserialize<Receipt>(run.Error[(start + marker.Length)..]); }
            catch (JsonException) { return IncompleteRun(); }
            if (receipt == null) return IncompleteRun();
            string actual = run.Output.ReplaceLineEndings("\n").TrimEnd('\n');
            if (receipt.ErrorType.Length != 0)
            {
                string hint = receipt.ErrorType == "EOFError" ? "The checker cannot answer input(). Use the supplied station reading instead."
                    : RadioDesk.ExplainPythonError(receipt.Trace);
                readings.Add(new(test.Label, test.Expected, receipt.ErrorType, false));
                error ??= new(GradeOutcomeKind.PythonError, hint, readings, receipt.ErrorType, receipt.Message, receipt.Line, receipt.Trace, actual, expected);
                continue;
            }
            bool matches = actual == test.Expected.ReplaceLineEndings("\n").TrimEnd('\n');
            bool technique = contract.Kind is not (TaskContractKind.RequiresTechnique or TaskContractKind.RequiresTechniqueAndType) || receipt.Technique;
            bool type = contract.Kind is not (TaskContractKind.RequiresType or TaskContractKind.RequiresTechniqueAndType) || !contract.RequireBoolType || receipt.Bool;
            readings.Add(new(test.Label, test.Expected, actual, matches && technique && type));
            if (!matches) problem += $"Under {test.Label}, expected {test.Expected}; received {(actual.Length == 0 ? "nothing (no output)" : actual)}. ";
            else if ((!type || !technique) && requirement.Length == 0)
                requirement = "The output text matched. " + (!type ? "Print the Boolean value itself. " : "") +
                    (!technique ? contract.StatedRequirement + " " : "");
        }
        if (error != null) return error;
        if (problem.Length == 0) problem = requirement;
        if (contract.Cases.Length > 1 && readings.Any(r => r.Actual != r.Expected))
            problem += $"Read {contract.RequireVariableName} each time so the result changes with the station input.";
        return new(problem.Length == 0 ? GradeOutcomeKind.Passed : GradeOutcomeKind.RequirementNotMet,
            problem.Length == 0 ? "Correct" : problem.Trim(), readings, ActualOutput: string.Join("\n", readings.Select(r => r.Actual)),
            ExpectedSummary: expected, UnmetRequirement: problem.Trim());
    }
}
