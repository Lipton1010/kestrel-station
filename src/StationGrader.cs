using System.Text.Json;
using System.Text.RegularExpressions;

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
    internal int OutputMatches { get; init; }
    internal bool RequirementMissed { get; init; }
    internal string StatedRequirement { get; init; } = "";
    internal string ReadInputCoaching { get; init; } = "";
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

        // Relay's named input guidance keeps its existing full-check verdict.
        bool hasInputCoaching = grade.ReadInputCoaching.Length > 0;
        string verdict = grade.RequirementMissed && grade.OutputMatches > 0 && !hasInputCoaching
            ? $"✗ Check: output matched on {grade.OutputMatches} of {grade.Readings.Count} states"
            : $"✗ Check: {grade.Readings.Count(r => r.Passed)} of {grade.Readings.Count} states matched";
        string nextStep = hasInputCoaching ? grade.ReadInputCoaching :
            "Find the first output marked '<- differs' or a CHECK row with different values. Compare it with the task rule, change one condition, and run again.";
        if (grade.RequirementMissed && grade.StatedRequirement.Length > 0)
            nextStep += " The graded requirement also applies: " + grade.StatedRequirement;
        return (verdict, nextStep);
    }
    /// <summary>ASCII table with one row per case. Output lines are joined with " / ".
    /// A null grade shows "Awaiting test". Non-ASCII characters are shown as escape sequences.</summary>
    internal static string Readout(GraderContract contract, GradeOutcome? grade)
    {
        static string Ascii(string text) => Regex.Replace(text.Replace('·', '-').Replace('—', '-').Replace('–', '-')
            .Replace('‘', '\'').Replace('’', '\'').Replace('“', '"').Replace('”', '"').Replace("→", "->").Replace("…", "..."),
            @"[^ -~]", m => $"\\u{(int)m.Value[0]:X4}");
        static string Output(string text) => Normalize(text) is { Length: > 0 } value
            ? Ascii(value.Replace("\n", " / ")) : "-- (no output)";

        List<(string State, string Expected, string Received, string Result)> rows =
            [("STATE", "EXPECTED", "RECEIVED", "RESULT")];
        for (int i = 0; i < contract.Cases.Length; i++)
        {
            var test = contract.Cases[i];
            var row = grade?.Readings.ElementAtOrDefault(i);
            string received = row == null ? "--" : Output(row.Actual);
            if (row?.ActualType is { Length: > 0 } type) received = $"\"{received}\" ({Ascii(type)})";
            rows.Add((Ascii(test.Label), Output(test.Expected), received, Result(row)));
        }
        int stateWidth = rows.Max(r => r.State.Length);
        int expectedWidth = rows.Max(r => r.Expected.Length);
        int receivedWidth = rows.Max(r => r.Received.Length);
        var table = rows.Select(r =>
            $"{r.State.PadRight(stateWidth)} | {r.Expected.PadRight(expectedWidth)} | {r.Received.PadRight(receivedWidth)} | {r.Result}").ToList();
        if (table.Max(line => line.Length) <= StackedThreshold) return string.Join(Environment.NewLine, table);
        return StackedReadout(contract, grade);
    }

    /// <summary>Rows wider than this switch to the stacked layout, so long multi-line reports stay readable instead of being
    /// shrunk to fit the width.</summary>
    internal const int StackedThreshold = 72;

    // One block per state: the result first, then expected and received output line by line (pure ASCII, aligned).
    // Received lines that differ from the expected line at the same position are marked after the text.
    private static string StackedReadout(GraderContract contract, GradeOutcome? grade)
    {
        static string Ascii(string text) => Regex.Replace(text.Replace('·', '-').Replace('—', '-').Replace('–', '-')
            .Replace('‘', '\'').Replace('’', '\'').Replace('“', '"').Replace('”', '"').Replace("→", "->").Replace("…", "..."),
            @"[^ -~]", m => $"\\u{(int)m.Value[0]:X4}");
        static string[] Lines(string text) => Normalize(text) is { Length: > 0 } value ? value.Split('\n').Select(Ascii).ToArray() : [];
        var output = new List<string>();
        for (int i = 0; i < contract.Cases.Length; i++)
        {
            var test = contract.Cases[i];
            var row = grade?.Readings.ElementAtOrDefault(i);
            if (i > 0) output.Add("");
            output.Add($"[{Result(row)}] {Ascii(test.Label)}");
            string[] expected = Lines(test.Expected);
            output.AddRange(expected.Length == 0 ? ["  expected  -- (no output)"] :
                expected.Select((line, n) => (n == 0 ? "  expected  " : "            ") + line));
            if (row == null) { output.Add("  received  --"); continue; }
            string[] received = Lines(row.Actual);
            if (received.Length == 0) { output.Add("  received  -- (no output)"); continue; }
            string tag = row.ActualType.Length > 0 ? $"  ({Ascii(row.ActualType)})" : "";
            output.AddRange(received.Select((line, n) => (n == 0 ? "  received  " : "            ") + line +
                (n >= expected.Length || expected[n] != line ? "  <- differs" : "") + (n == received.Length - 1 ? tag : "")));
            if (received.Length < expected.Length)
                output.Add($"            -- {expected.Length - received.Length} expected line(s) missing");
        }
        return string.Join(Environment.NewLine, output);
    }

    // Relay's existing instrument has fixed widths, Boolean inputs, and a physical lamp.
    internal static string Readout(GraderContract contract, GradeOutcome? grade, bool relayPassed, bool showOfflineLamp)
    {
        var lines = new List<string> { "STATE INPUT EXPECTED RECEIVED       LAMP   RESULT" };
        for (int i = 0; i < contract.Cases.Length; i++)
        {
            var test = contract.Cases[i];
            var row = grade?.Readings.ElementAtOrDefault(i);
            string actual = row == null ? "--" : row.Actual.Length == 0 ? "-- (no output)" :
                Regex.Replace(row.Actual, @"[^ -~]", "?");
            if (actual.Length > 14) actual = actual[..11] + "...";
            bool lit = relayPassed && i == 1;
            lines.Add($"{(char)('A' + i),-5} {test.Input,-5} {test.Expected,-8} {actual,-14} {(lit ? "[LIT]" : "[DARK]"),-6} {Result(row)}");
        }
        if (relayPassed && showOfflineLamp) lines.Add("[OFFLINE LAMP LIT]");
        return string.Join(Environment.NewLine, lines);
    }

    private static string Result(StateReading? row) => row == null ? "Awaiting test" : row.Passed ? "PASS" : "CHECK";
    private static string Normalize(string output) =>
        string.Join("\n", output.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')
            .Select(line => line.TrimEnd(' ', '\t'))).TrimEnd('\n');

    internal static bool InjectFailureForTest { get; set; }
    internal const string Incomplete = "The check did not complete — your draft is preserved. Try running again.";
    internal static string CaseHint(string name) => $"Python is case-sensitive. The built-in Boolean values are True and False. Lowercase '{name}' is read as a variable name, and no variable by that name exists here.";
    private const int TimeLimitSeconds = 8;
    private const string TimeoutCoaching = "Your program did not finish within 8 seconds — check for a loop that never ends or an input() call the checker cannot answer.";
    private const string TimeoutMessage = "Execution timed out after 8 seconds";
    private sealed record Receipt(bool Technique, string?[] Types, string ErrorType, string Message, int? Line, string Trace,
        bool InputExhausted, bool TimedOut);
    private static readonly JsonSerializerOptions ReceiptOptions = new() { RespectRequiredConstructorParameters = true };
    private const string Harness = """
import ast, base64, builtins, contextlib, copy, io, json, linecache, os, sys, threading, traceback

def qualified_name(node):
    if isinstance(node, ast.Name):
        return node.id
    if isinstance(node, ast.Attribute) and isinstance(node.value, ast.Name) and node.value.id == 'builtins':
        return node.attr
    return ''

def exception_names(node):
    if not isinstance(node, ast.ExceptHandler):
        return set()
    if node.type is None:
        return {'*'}
    if isinstance(node.type, ast.Tuple):
        return {qualified_name(item) for item in node.type.elts}
    return {qualified_name(node.type)}

def imports(node, module):
    def matches(name):
        return name == module or name.startswith(module + '.')
    if isinstance(node, ast.Import):
        return any(matches(alias.name) for alias in node.names)
    return isinstance(node, ast.ImportFrom) and node.level == 0 and matches(node.module)

def branch_chain(node):
    if not isinstance(node, ast.If) or len(node.orelse) != 1 or not isinstance(node.orelse[0], ast.If):
        return False
    branch = node.orelse[0]
    while len(branch.orelse) == 1 and isinstance(branch.orelse[0], ast.If):
        branch = branch.orelse[0]
    return bool(branch.orelse)

def attribute_call(node, name):
    return isinstance(node, ast.Call) and isinstance(node.func, ast.Attribute) and node.func.attr == name

def named_call(node, name):
    return isinstance(node, ast.Call) and qualified_name(node.func) == name

def slice_access(node):
    return isinstance(node, ast.Subscript) and (
        isinstance(node.slice, ast.Slice) or
        isinstance(node.slice, ast.Tuple) and any(isinstance(item, ast.Slice) for item in node.slice.elts))

def class_member(node, initializer):
    return isinstance(node, ast.ClassDef) and any(
        isinstance(stmt, (ast.FunctionDef, ast.AsyncFunctionDef)) and (stmt.name == '__init__') == initializer
        for stmt in node.body)

checks = {
    'int-call': lambda n: named_call(n, 'int'),
    'str-call': lambda n: named_call(n, 'str'),
    'comparison': lambda n: isinstance(n, ast.Compare),
    'and': lambda n: isinstance(n, ast.BoolOp) and isinstance(n.op, ast.And),
    'or': lambda n: isinstance(n, ast.BoolOp) and isinstance(n.op, ast.Or),
    'not': lambda n: isinstance(n, ast.UnaryOp) and isinstance(n.op, ast.Not),
    'if-elif-else': branch_chain,
    'fstring': lambda n: isinstance(n, ast.JoinedStr),
    'while': lambda n: isinstance(n, ast.While),
    'for': lambda n: isinstance(n, (ast.For, ast.AsyncFor)),
    'list-index': lambda n: isinstance(n, ast.Subscript) and not slice_access(n),
    'slice': slice_access,
    'append': lambda n: attribute_call(n, 'append'),
    'def-return': lambda n: isinstance(n, ast.Return) and n.value is not None,
    'tuple-unpack': lambda n: isinstance(n, (ast.Tuple, ast.List)) and isinstance(n.ctx, ast.Store) and bool(n.elts),
    'dict': lambda n: isinstance(n, (ast.Dict, ast.DictComp)) or named_call(n, 'dict'),
    'dict-get': lambda n: attribute_call(n, 'get'),
    'set': lambda n: isinstance(n, (ast.Set, ast.SetComp)) or named_call(n, 'set'),
    'split': lambda n: attribute_call(n, 'split'),
    'strip': lambda n: attribute_call(n, 'strip'),
    'listcomp': lambda n: isinstance(n, ast.ListComp),
    'except:ValueError': lambda n: 'ValueError' in exception_names(n),
    'except:KeyError': lambda n: 'KeyError' in exception_names(n),
    'no-bare-except': lambda n: bool(exception_names(n) & {'*', 'Exception', 'BaseException'}),
    'import:json': lambda n: imports(n, 'json'),
    'import:os': lambda n: imports(n, 'os'),
    'class-init': lambda n: class_member(n, True),
    'method': lambda n: class_member(n, False),
}

def check_techniques(tree, techniques):
    nodes = list(ast.walk(tree))
    return all(any(map(checks[token], nodes)) == (token != 'no-bare-except') for token in techniques)

config = json.loads(base64.b64decode(config64))
src, marker, name = config['source'], config['marker'], config['name']
after, stdin, techniques = config['after'], config['stdin'], config['techniques']
if any(token not in checks for token in techniques):
    raise ValueError('Unknown station technique')
filename = 'radio_script.py'
after_filename = 'station_after.py'
scope = {'__name__': '__main__'}
types = {}
original_print, original_input, receipt_stream = builtins.print, builtins.input, sys.stderr
receipt = dict(Technique=False, ErrorType='', Message='', Line=None, Trace='',
               InputExhausted=False, TimedOut=False)

def capture(*args, **kwargs):
    stream = kwargs.get('file')
    original_print(*args, **kwargs)
    if stream is None or stream is sys.stdout:
        # Only the distinct types (in first-seen order) are needed to grade a case.
        types[type(args[0]).__name__ if len(args) == 1 else None] = None

def station_input(prompt='', /):
    try:
        return original_input()
    except EOFError:
        error = EOFError(f'Your program asked for more input() than the station supplies ({len(stdin)} lines).')
        error._kestrel_input = marker
        raise error from None

def reads(node):
    return any(isinstance(n, ast.Name) and isinstance(n.ctx, ast.Load) and n.id == name for n in ast.walk(node))

def observed_not(value):
    receipt['Technique'] = True
    return value

probe_name = '_kestrel_not_' + marker
class ObserveNot(ast.NodeTransformer):
    def visit_UnaryOp(self, node):
        qualifying = isinstance(node.op, ast.Not) and (not name or reads(node.operand))
        self.generic_visit(node)
        if qualifying:
            call = ast.Call(func=ast.Name(id=probe_name, ctx=ast.Load()), args=[node], keywords=[])
            return ast.copy_location(call, node)
        return node

injections = {key: ast.literal_eval(value) for key, value in config['inject'].items()}
if name and config['state'] is not None:
    injections[name] = config['state']
inject_name = '_kestrel_inject_' + marker

def injected_value(key):
    return copy.deepcopy(injections[key])

def rewrite_inputs(tree):
    scope.update(copy.deepcopy(injections))
    scope[inject_name] = injected_value
    body = []
    for stmt in tree.body:
        body.append(stmt)
        if isinstance(stmt, ast.Assign):
            targets = stmt.targets
        elif isinstance(stmt, ast.AnnAssign):
            targets = [stmt.target]
        else:
            continue
        direct = [target.id for target in targets if isinstance(target, ast.Name) and target.id in injections]
        # Preserve chained assignment's shared value. Additional injected names keep their own readings.
        replaced = direct[0] if direct else None
        def value(key):
            return ast.Call(func=ast.Name(id=inject_name, ctx=ast.Load()), args=[ast.Constant(key)], keywords=[])
        if replaced is not None:
            stmt.value = ast.copy_location(value(replaced), stmt)
        names = dict.fromkeys(n.id for target in targets for n in ast.walk(target)
                              if isinstance(n, ast.Name) and isinstance(n.ctx, ast.Store) and n.id in injections)
        for key in names:
            if key != replaced:
                assign = ast.Assign(targets=[ast.Name(id=key, ctx=ast.Store())], value=value(key))
                body.append(ast.copy_location(assign, stmt))
    tree.body = body

def learner_frames(stack):
    return traceback.StackSummary.from_list([frame for frame in stack if frame.filename == filename])

def strip_internal_frames(info):
    info.stack = learner_frames(info.stack)
    for child in info.exceptions or ():
        strip_internal_frames(child)

def report_error(error):
    info = traceback.TracebackException.from_exception(error)
    strip_internal_frames(info)
    line = info.stack[-1].lineno if info.stack else None
    if isinstance(error, SyntaxError) and error.filename == filename:
        line = error.lineno
    receipt.update(ErrorType=type(error).__name__, Message=str(error), Line=line,
                   Trace=''.join(info.format(chain=False)),
                   InputExhausted=getattr(error, '_kestrel_input', None) == marker)

def send_receipt(data):
    original_print(marker + json.dumps(dict(data, Types=list(types))), file=receipt_stream)

main_thread = threading.get_ident()
timeout_message = f"Execution timed out after {config['timeout']} seconds"
def timed_out():
    frames = learner_frames(traceback.extract_stack(sys._current_frames()[main_thread]))
    line = frames[-1].lineno if frames else None
    trace = ('Traceback (most recent call last):\n' + ''.join(frames.format())) if frames else ''
    send_receipt(dict(receipt, ErrorType='TimeoutError', Message=timeout_message, Line=line,
                      Trace=trace + 'TimeoutError: ' + timeout_message + '\n', TimedOut=True))
    os._exit(0)

def run():
    # Authored case setup is outside the learner exception handler.
    after_code = compile(after, after_filename, 'exec') if after else None
    os.environ.update(config['env'])
    if stdin:
        sys.stdin = io.StringIO(''.join(line + '\n' for line in stdin))
        builtins.input = station_input
    linecache.cache[filename] = (len(src), None, src.splitlines(True), filename)
    try:
        tree = ast.parse(src, filename)
        code = compile(tree, filename, 'exec')
    except (SyntaxError, ValueError) as error:
        report_error(error)
        return
    need_not = config['need_not']
    matches_techniques = check_techniques(tree, techniques)
    if need_not:
        scope[probe_name] = observed_not
        tree = ObserveNot().visit(tree)
    else:
        receipt['Technique'] = not name or reads(tree)
    if injections:
        rewrite_inputs(tree)
    if need_not or injections:
        code = compile(ast.fix_missing_locations(tree), filename, 'exec')

    builtins.print = capture
    watchdog = threading.Timer(config['timeout'], timed_out)
    watchdog.daemon = True
    # Learner stderr must not crowd the receipt out of the runner's bounded stderr pipe.
    with open(os.devnull, 'w', encoding='utf8') as discard, contextlib.redirect_stderr(discard):
        watchdog.start()
        try:
            if after_code is None:
                exec(code, scope)
            else:
                with contextlib.redirect_stdout(discard):
                    exec(code, scope)
                types.clear()
                exec(after_code, scope)
        except BaseException as error:
            report_error(error)
        finally:
            watchdog.cancel()
    receipt['Technique'] = receipt['Technique'] and matches_techniques

run()
send_receipt(receipt)
""";

    private static string ExplainLearnerError(Receipt receipt)
    {
        string header = receipt.Line is int n ? $"Line {n} · " : "";
        string message = receipt.Message.Split('\n', 2)[0].TrimEnd('\r', '.');
        if (!receipt.ErrorType.EndsWith("Error", StringComparison.Ordinal) &&
            !receipt.ErrorType.EndsWith("Exception", StringComparison.Ordinal) ||
            receipt.ErrorType is "Error" or "Exception")
            return $"{header}{receipt.ErrorType}: {message}. Open the Python traceback for the details.";

        string verdict = $"{receipt.ErrorType}: {message}";
        // Keep Python's suggestions while restricting coaching to the actual exception kind.
        string diagnostic = receipt.Trace.Split('\n').FirstOrDefault(line =>
            line.StartsWith(verdict, StringComparison.Ordinal)) ?? verdict;
        string frame = receipt.Line is int line ? $"  File \"radio_script.py\", line {line}\n" : "";
        return RadioDesk.ExplainPythonError(frame + diagnostic);
    }

    internal static async Task<GradeOutcome> CheckAsync(RadioRunner runner, GraderContract contract, string source)
    {
        List<StateReading> readings = [];
        GradeOutcome IncompleteRun() => new(GradeOutcomeKind.CheckerFailure, Incomplete, readings);
        if (InjectFailureForTest || Environment.GetEnvironmentVariable("KESTREL_SIMULATE_CHECKER_FAILURE") == "1") return IncompleteRun();
        bool checkTechnique = contract.Kind is TaskContractKind.RequiresTechnique or TaskContractKind.RequiresTechniqueAndType;
        bool checkType = contract.Kind is TaskContractKind.RequiresType or TaskContractKind.RequiresTechniqueAndType;
        string requiredType = !checkType ? "" : contract.RequireType.Length > 0 ? contract.RequireType : contract.RequireBoolType ? "bool" : "";
        bool legacyBool = checkType && contract.RequireType.Length == 0 && contract.RequireBoolType;
        var outputProblems = new List<string>();
        bool techniqueMissed = false, typeMissed = false;
        string wrongType = "";
        string expected = string.Join(", ", contract.Cases.Select(c => $"{c.Label} → {c.Expected}"));
        GradeOutcome? error = null;
        foreach (var test in contract.Cases)
        {
            string marker = Guid.NewGuid().ToString("N");
            var config = JsonSerializer.SerializeToUtf8Bytes(new
            {
                source,
                marker,
                name = contract.RequireVariableName,
                state = test.Input,
                need_not = checkTechnique && contract.RequireNotOperator,
                techniques = checkTechnique ? contract.Techniques : [],
                stdin = test.Stdin,
                inject = test.Inject,
                env = test.Env,
                after = test.After,
                timeout = TimeLimitSeconds
            });
            string header = $"config64 = '{Convert.ToBase64String(config)}'\n";
            var running = runner.RunAsync(header + Harness, _ => { }, closeInput: true);
            RunResult run;
            try { run = await running.WaitAsync(TimeSpan.FromSeconds(TimeLimitSeconds + 1)); }
            catch (TimeoutException)
            {
                runner.Stop();
                await running;
                readings.Add(new(test.Label, test.Expected, "TimeoutError", false));
                return new(GradeOutcomeKind.PythonError, TimeoutCoaching, readings, "TimeoutError", TimeoutMessage, ExpectedSummary: expected);
            }
            int start = run.Error.LastIndexOf(marker, StringComparison.Ordinal);
            if (!run.Success || start < 0) return IncompleteRun();
            Receipt? receipt;
            var receiptLine = run.Error.AsSpan(start + marker.Length);
            int lineEnd = receiptLine.IndexOf('\n');
            if (lineEnd >= 0) receiptLine = receiptLine[..lineEnd];
            try { receipt = JsonSerializer.Deserialize<Receipt>(receiptLine, ReceiptOptions); }
            catch (JsonException) { return IncompleteRun(); }
            if (receipt is not { Types: not null, ErrorType: not null, Message: not null, Trace: not null })
                return IncompleteRun();
            string actual = Normalize(run.Output);
            if (receipt.ErrorType.Length != 0)
            {
                string hint = receipt switch
                {
                    { TimedOut: true } => TimeoutCoaching,
                    { InputExhausted: true } => receipt.Message,
                    { ErrorType: "EOFError" } when test.Stdin.Length == 0 => "The checker cannot answer input(). Use the supplied station reading instead.",
                    _ => ExplainLearnerError(receipt)
                };
                readings.Add(new(test.Label, test.Expected, receipt.ErrorType, false));
                if (receipt.TimedOut)
                    return new(GradeOutcomeKind.PythonError, hint, readings, receipt.ErrorType, receipt.Message, receipt.Line, receipt.Trace, actual, expected);
                error ??= new(GradeOutcomeKind.PythonError, hint, readings, receipt.ErrorType, receipt.Message, receipt.Line, receipt.Trace, actual, expected);
                continue;
            }
            bool matches = actual == Normalize(test.Expected);
            bool technique = !checkTechnique || receipt.Technique;
            string? actualType = receipt.Types.FirstOrDefault(t => t != null && t != requiredType);
            bool type = requiredType.Length == 0 || (actualType == null &&
                receipt.Types.Contains(requiredType) && (!legacyBool || !receipt.Types.Contains(null)));
            readings.Add(new(test.Label, test.Expected, actual, matches && technique && type)
            {
                ActualType = matches && !type ? actualType ?? "" : ""
            });
            techniqueMissed |= !technique;
            typeMissed |= !type;
            if (!matches)
            {
                outputProblems.Add($"Under {test.Label}, expected {test.Expected}; received {(actual.Length == 0 ? "nothing (no output)" : actual)}.");
                continue;
            }
            if (!type && wrongType.Length == 0) wrongType = actualType ?? "";
        }
        if (error != null) return error;
        string problem = string.Join(" ", outputProblems);
        string readInputCoaching = "";
        if (outputProblems.Count > 0 && contract.Cases.Length > 1 && contract.RequireVariableName.Length > 0)
        {
            readInputCoaching = $"Read {contract.RequireVariableName} each time so the result changes with the station input.";
            problem += " " + readInputCoaching;
        }
        if (problem.Length == 0 && (techniqueMissed || typeMissed))
        {
            var requirement = new List<string> { "The output text matched." };
            if (!legacyBool && techniqueMissed && contract.StatedRequirement.Length > 0) requirement.Add(contract.StatedRequirement);
            if (typeMissed)
            {
                requirement.Add(requiredType == "bool" ? "Print the Boolean value itself." : $"Print a single {requiredType} value at a time.");
                if (wrongType.Length > 0) requirement.Add($"The check received a value of type {wrongType}.");
            }
            if (legacyBool && techniqueMissed && contract.StatedRequirement.Length > 0) requirement.Add(contract.StatedRequirement);
            problem = string.Join(" ", requirement);
        }
        return new(problem.Length == 0 ? GradeOutcomeKind.Passed : GradeOutcomeKind.RequirementNotMet,
            problem.Length == 0 ? "Correct" : problem, readings, ActualOutput: string.Join("\n", readings.Select(r => r.Actual)),
            ExpectedSummary: expected, UnmetRequirement: problem)
        {
            OutputMatches = readings.Count - outputProblems.Count,
            RequirementMissed = techniqueMissed || typeMissed,
            StatedRequirement = contract.StatedRequirement,
            ReadInputCoaching = readInputCoaching
        };
    }
}
