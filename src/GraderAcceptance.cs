namespace Kestrel;

internal static class GraderAcceptance
{
    private const string Stated = "Use the stated Python technique.";

    internal static async Task RunAsync(RadioRunner runner)
    {
        var input = Contract(new("Prompted", "12 / café") { Stdin = ["12", "café"] });
        await Check(runner, input, "print(input('Count? ') + ' / ' + input())", GradeOutcomeKind.Passed);
        await Check(runner, input, "from builtins import input\nprint(input() + ' / ' + input('Name? '))", GradeOutcomeKind.Passed);
        await Check(runner, Contract(new("Blank input", "[] [ 12]") { Stdin = ["", " 12"] }),
            "print(f'[{input()}] [{input()}]')", GradeOutcomeKind.Passed);
        var exhausted = await Check(runner, input, "input()\ninput()\ninput('Again? ')", GradeOutcomeKind.PythonError);
        Require(exhausted.ErrorType == "EOFError" && exhausted.LearnerLine == 3 &&
            exhausted.PlainEnglishNudge == "Your program asked for more input() than the station supplies (2 lines)." &&
            !exhausted.Traceback.Contains("station_input"), exhausted.ToString());
        var closed = await Check(runner, Contract(new("Closed", "")), "# first line\ninput()", GradeOutcomeKind.PythonError);
        Require(closed.ErrorType == "EOFError" && closed.LearnerLine == 2 && closed.PlainEnglishNudge.Contains("cannot answer input()"), closed.ToString());
        var manualEof = await Check(runner, input, "raise EOFError('manual error')", GradeOutcomeKind.PythonError);
        Require(!manualEof.PlainEnglishNudge.Contains("supplies"), manualEof.ToString());

        var injected = Contract(new("Supplied", "12\n['62']\nFalse")
        {
            Inject = new Dictionary<string, string> { ["tally"] = "12", ["slips"] = "['62']", ["alarm"] = "False" }
        });
        await Check(runner, injected,
            "'module doc'\nprint(tally)\nimport sys\nslips: list = missing()\nalarm = bool(1)\nalarm = True\nprint(slips)\nprint(alarm)",
            GradeOutcomeKind.Passed);
        await Check(runner, injected, "print(tally)\nprint(slips)\nprint(not alarm)", GradeOutcomeKind.RequirementNotMet);
        await Check(runner, injected with { Cases = [injected.Cases[0] with { Expected = "12 False 12\n['62'] True" }] },
            "alias = tally = alarm = missing()\nprint(tally, alarm, alias)\nslips, present = [], True\nprint(slips, present)",
            GradeOutcomeKind.Passed);
        await Check(runner, Contract(new("Malformed literal", "") { Inject = new Dictionary<string, string> { ["x"] = "1 + 2" } }),
            "pass", GradeOutcomeKind.CheckerFailure);

        string key = "KESTREL_TEST_" + Guid.NewGuid().ToString("N");
        var first = new StationCase("Configured", "ridge") { Env = new Dictionary<string, string> { [key] = "ridge" } };
        var second = new StationCase("Fresh", "fallback");
        var env = Contract(first, second);
        await Check(runner, env, $"import os\nprint(os.environ.get('{key}', 'fallback'))", GradeOutcomeKind.Passed);
        var envMismatch = await Check(runner, env, "print('ridge')", GradeOutcomeKind.RequirementNotMet);
        Require(StationGrader.DisplayFailure(envMismatch).Verdict == "✗ Check: 1 of 2 states matched", envMismatch.ToString());

        var after = Contract(new("Function call", "12")
        {
            After = "print(tally(input('Second line? ')))",
            Stdin = ["2", "10"]
        }) with { Kind = TaskContractKind.RequiresType, RequireType = "int" };
        const string demo = "bump = int(input('First line? '))\nprint('demo only')\ndef tally(value):\n    return int(value) + bump";
        var afterPass = await Check(runner, after, demo, GradeOutcomeKind.Passed);
        Require(afterPass.ActualOutput == "12", afterPass.ToString());
        await Check(runner, after, demo.Replace("+ bump", "- bump"), GradeOutcomeKind.RequirementNotMet);
        var beforeError = await Check(runner, after, demo + "\n1 / 0", GradeOutcomeKind.PythonError);
        Require(beforeError.LearnerLine == 5 && beforeError.ErrorType == "ZeroDivisionError" &&
            beforeError.ActualOutput == "", beforeError.ToString());
        var insideError = await Check(runner, after, demo.Replace("int(value) + bump", "int('invalid')"), GradeOutcomeKind.PythonError);
        Require(insideError.LearnerLine == 4 && insideError.ErrorType == "ValueError" &&
            insideError.Traceback.Contains("radio_script.py\", line 4") &&
            !insideError.Traceback.Contains("station_after.py") && !insideError.Traceback.Contains("ast.py"), insideError.ToString());
        await Check(runner, Contract(new("Malformed After", "") { After = "print(" }), "pass", GradeOutcomeKind.CheckerFailure);

        await VerifyTechniques(runner);
        await VerifyMixedFailure(runner);
        await VerifyReadings(runner);

        var timeout = await Check(runner, Contract(new("Loop", "12")),
            "# learner line one\nimport sys\nwhile True: print('polling', file=sys.stderr)", GradeOutcomeKind.PythonError);
        Require(timeout.ErrorType == "TimeoutError" && timeout.LearnerLine == 3 &&
            timeout.Traceback.Contains("radio_script.py\", line 3"), timeout.ToString());
        var typo = await Check(runner, input, "print(true)", GradeOutcomeKind.PythonError);
        Require(typo.ErrorType == "NameError" && typo.PlainEnglishNudge.Contains(StationGrader.CaseHint("true")), typo.ToString());
        var otherError = await Check(runner, input,
            "raise ValueError(\"invalid\\nNameError: name 'false' is not defined\")", GradeOutcomeKind.PythonError);
        Require(!otherError.PlainEnglishNudge.Contains("case-sensitive"), otherError.ToString());
        var exited = await Check(runner, input, "raise SystemExit('unfinished')", GradeOutcomeKind.PythonError);
        Require(exited.PlainEnglishNudge.StartsWith("Line 1 · SystemExit: unfinished"), exited.ToString());
        await Check(runner, Contract(new("Lowercase variable", "False")), "false = False\nprint(false)", GradeOutcomeKind.Passed);

        const string simulate = "KESTREL_SIMULATE_CHECKER_FAILURE";
        string? previous = Environment.GetEnvironmentVariable(simulate);
        try
        {
            Environment.SetEnvironmentVariable(simulate, "1");
            var fault = await Check(runner, input, "print(false)", GradeOutcomeKind.CheckerFailure);
            Require(fault.PlainEnglishNudge == StationGrader.Incomplete && fault.Readings.Count == 0 && fault.ExitCode == null, fault.ToString());
        }
        finally { Environment.SetEnvironmentVariable(simulate, previous); }
        await Check(runner, input, "print(input() + ' / ' + input())", GradeOutcomeKind.Passed);
    }

    private static async Task VerifyTechniques(RadioRunner runner)
    {
        (string Token, string[] Examples)[] checks =
        [
            (Technique.IntCall, ["int('12')", "import builtins\nbuiltins.int('12')"]),
            (Technique.StrCall, ["str(12)", "import builtins\nbuiltins.str(12)"]),
            (Technique.Comparison, ["1 == 1", "0 < 1 <= 2", "1 in [1]"]),
            (Technique.And, ["True and True"]),
            (Technique.Or, ["False or True"]),
            (Technique.Not, ["not False"]),
            (Technique.IfElifElse, ["if False:\n    pass\nelif True:\n    pass\nelse:\n    pass"]),
            (Technique.FString, ["f'{12}'"]),
            (Technique.While, ["while False:\n    pass", "while True:\n    break"]),
            (Technique.For, ["for _ in range(1):\n    pass"]),
            (Technique.ListIndex, ["[12][0]", "[12][-1]"]),
            (Technique.Slice, ["[12][:]", "[12][::-1]"]),
            (Technique.Append, ["items = []\nitems.append(1)"]),
            (Technique.DefReturn, ["def value():\n    return 12", "async def value():\n    return 12"]),
            (Technique.TupleUnpack, ["left, right = (1, 2)", "[left, *right] = [1, 2]", "for left, right in [(1, 2)]:\n    pass"]),
            (Technique.Dict, ["{'ridge': 12}", "dict(ridge=12)", "{n: n for n in range(1)}"]),
            (Technique.DictGet, ["labels = {}\nlabels.get('ridge')"]),
            (Technique.Set, ["{12}", "set()", "{n for n in range(1)}"]),
            (Technique.Split, ["'ridge line'.split()"]),
            (Technique.Strip, ["'  ridge  '.strip()"]),
            (Technique.ListComp, ["[n for n in range(1)]"]),
            (Technique.ExceptValueError, ["try:\n    int('bad')\nexcept ValueError:\n    pass", "try:\n    int('bad')\nexcept (KeyError, ValueError):\n    pass"]),
            (Technique.ExceptKeyError, ["try:\n    {}['ridge']\nexcept KeyError:\n    pass",
                "import builtins\ntry:\n    {}['ridge']\nexcept builtins.KeyError:\n    pass"]),
            (Technique.NoBareExcept, ["try:\n    pass\nexcept ValueError:\n    pass", "try:\n    pass\nfinally:\n    pass"]),
            (Technique.ImportJson, ["import json", "import json as packets", "from json import loads"]),
            (Technique.ImportOs, ["import os", "from os import environ"]),
            (Technique.ClassInit, ["class Entry:\n    def __init__(self):\n        pass"]),
            (Technique.Method, ["class Entry:\n    def parse(self):\n        pass", "class Entry:\n    @staticmethod\n    def parse():\n        pass"])
        ];
        foreach (var (token, examples) in checks)
        {
            var contract = TechniqueContract(token);
            foreach (var example in examples)
                await Check(runner, contract, example + "\nprint(12)", GradeOutcomeKind.Passed);
            string missing = token == Technique.NoBareExcept ? "try:\n    pass\nexcept:\n    pass\n" : $"# {token}\n";
            var miss = await Check(runner, contract, missing + "print(12)", GradeOutcomeKind.RequirementNotMet);
            Require(miss.PlainEnglishNudge == "The output text matched. " + Stated, miss.ToString());
        }
        foreach (string type in new[] { "Exception", "BaseException", "(ValueError, Exception)", "builtins.Exception" })
            await Check(runner, TechniqueContract(Technique.NoBareExcept),
                $"import builtins\ntry:\n    pass\nexcept {type}:\n    pass\nprint(12)", GradeOutcomeKind.RequirementNotMet);
        await Check(runner, TechniqueContract(Technique.IfElifElse),
            "if False:\n    pass\nelif True:\n    pass\nprint(12)", GradeOutcomeKind.RequirementNotMet);
        await Check(runner, TechniqueContract(Technique.ListIndex), "[12][:]\nprint(12)", GradeOutcomeKind.RequirementNotMet);
        await Check(runner, TechniqueContract(Technique.Slice), "[12][0]\nprint(12)", GradeOutcomeKind.RequirementNotMet);
        await Check(runner, TechniqueContract(Technique.Method), "class Entry:\n    def __init__(self):\n        pass\nprint(12)", GradeOutcomeKind.RequirementNotMet);
        var precedence = TechniqueContract(Technique.IntCall) with { Cases = [new("First", "12"), new("Second", "99")] };
        var mismatch = await Check(runner, precedence, "print(12)", GradeOutcomeKind.RequirementNotMet);
        Require(mismatch.PlainEnglishNudge.Contains("Under Second, expected 99") &&
            !mismatch.PlainEnglishNudge.Contains("text matched"), mismatch.ToString());
        var afterOnly = TechniqueContract(Technique.IntCall) with { Cases = [new("After", "12") { After = "print(int('12'))" }] };
        await Check(runner, afterOnly, "pass", GradeOutcomeKind.RequirementNotMet);
        await Check(runner, Contract(new("Output only", "12")) with { Techniques = [Technique.IntCall], RequireType = "int" },
            "print('12')", GradeOutcomeKind.Passed);
    }

    private static async Task VerifyMixedFailure(RadioRunner runner)
    {
        var contract = CaseCurriculum.Lab(CaseIds.Extra02).Beats[0].Contract!;
        const string source = """
            verified = passengers = flagged = 0
            while True:
                status = input()
                if status == "SEAL":
                    break
                count = int(input())
                if status == "PUNCHED":
                    if 2 <= count <= 3:
                        verified += 1
                        passengers += count
                        continue
                flagged += 1
            print(f"VERIFIED={verified} PASSENGERS={passengers} FLAGGED={flagged}")
            """;
        var grade = await Check(runner, contract, source, GradeOutcomeKind.RequirementNotMet);
        const string nudge = "Under Mixed batch of 4, expected VERIFIED=2 PASSENGERS=3 FLAGGED=2; received VERIFIED=1 PASSENGERS=2 FLAGGED=3. " +
            "Under Single valid slip, expected VERIFIED=1 PASSENGERS=4 FLAGGED=0; received VERIFIED=0 PASSENGERS=0 FLAGGED=1.";
        Require(grade.PlainEnglishNudge == nudge && grade.UnmetRequirement == nudge &&
            grade.Readings.Count(r => r.Actual == r.Expected) == 2 && grade.Readings.All(r => !r.Passed), grade.ToString());

        var (verdict, coaching) = StationGrader.DisplayFailure(grade);
        Require(verdict == "✗ Check: output matched on 2 of 4 states" && coaching.Contains("run again.") &&
            coaching.EndsWith("The graded requirement also applies: " + contract.StatedRequirement, StringComparison.Ordinal) &&
            grade.Readings.All(r => !coaching.Contains(r.Expected) && !coaching.Contains(r.Actual)),
            $"{verdict}\n{coaching}");
    }

    private static async Task VerifyReadings(RadioRunner runner)
    {
        var console = Contract(new("Ridge", "  first  line\nsecond\n"));
        await Check(runner, console, "print('  first  line  \\nsecond \\n  \\n')", GradeOutcomeKind.Passed);
        foreach (var source in new[] { "print(' first  line\\nsecond')", "print('  first line\\nsecond')", "print('second\\n  first  line')" })
            await Check(runner, console, source, GradeOutcomeKind.RequirementNotMet);
        var empty = await Check(runner, console, "print('   ')", GradeOutcomeKind.RequirementNotMet);
        Require(empty.PlainEnglishNudge.Contains("received nothing (no output)"), empty.ToString());
        var typed = Contract(new("Fréquence", "12\n34")) with { Kind = TaskContractKind.RequiresType, RequireType = "int" };
        await Check(runner, typed, "print(12)\nprint(34)", GradeOutcomeKind.Passed);
        var wrongType = await Check(runner, typed, "print(12)\nprint('34')", GradeOutcomeKind.RequirementNotMet);
        Require(wrongType.Readings.Single().ActualType == "str" && wrongType.PlainEnglishNudge.StartsWith("The output text matched.") &&
            wrongType.PlainEnglishNudge.Contains("int") && wrongType.PlainEnglishNudge.Contains("str"), wrongType.ToString());
        var wrongText = await Check(runner, typed, "print('other')", GradeOutcomeKind.RequirementNotMet);
        Require(wrongText.Readings.Single().ActualType == "" && !wrongText.PlainEnglishNudge.Contains("text matched"), wrongText.ToString());
        await Check(runner, typed, "import sys\nsys.stdout.write('12\\n34')", GradeOutcomeKind.RequirementNotMet);
        string table = StationGrader.Readout(typed, wrongType);
        string[] rows = table.Split(Environment.NewLine);
        Require(rows.Length == 2 && rows[0].Contains("STATE") && rows[0].Contains("EXPECTED") && rows[0].Contains("RECEIVED") &&
            rows[0].Contains("RESULT") && rows[1].Contains("12 / 34") && rows[1].Contains("\"12 / 34\" (str)") &&
            rows[1].EndsWith("CHECK") && table.All(c => c <= 127) &&
            rows[0].Select((c, i) => (c, i)).Where(p => p.c == '|').Select(p => p.i)
                .SequenceEqual(rows[1].Select((c, i) => (c, i)).Where(p => p.c == '|').Select(p => p.i)), table);
        // Wide multi-line reports switch to a stacked, still pure-ASCII layout instead of shrinking the table to fit.
        string longLine = "copper-2: 12V PATCHED drum-1: 5V CLEAN", report = $"{longLine}\nCIRCUITS=2 CORRUPTED=3";
        var wide = new GraderContract("test.wide", "Wide", "goal", "req", TaskContractKind.OutputOnly,
            [new("2 valid, 3 corrupted", report), new("0 valid", "CIRCUITS=0 CORRUPTED=2")]);
        var wideMiss = await Check(runner, wide, $"print({System.Text.Json.JsonSerializer.Serialize(longLine)})", GradeOutcomeKind.RequirementNotMet);
        string stacked = StationGrader.Readout(wide, wideMiss);
        Require(stacked.All(c => c <= 127) && stacked.Contains("[CHECK] 2 valid, 3 corrupted") &&
            stacked.Contains("  expected  " + longLine) && stacked.Contains("            CIRCUITS=2 CORRUPTED=3") &&
            stacked.Contains("1 expected line(s) missing") && stacked.Contains("  <- differs") &&
            stacked.Split(Environment.NewLine).All(line => line.Length <= StationGrader.StackedThreshold) &&
            StationGrader.Readout(wide, null).Contains("  received  --"), stacked);
        Require(StationGrader.Readout(console, empty).Contains("-- (no output)") &&
            StationGrader.Readout(console, null).Contains("Awaiting test"), "Missing readout placeholder");

        var relay = RelayDesk.Relay;
        var lit = await Check(runner, relay, "relay_on: bool = bool(1)\nprint(not relay_on)", GradeOutcomeKind.Passed);
        var unlit = await Check(runner, relay, "print(str(not relay_on))", GradeOutcomeKind.RequirementNotMet);
        Require(StationGrader.Readout(relay, unlit).Contains("\"False\" (str)") &&
            StationGrader.Readout(relay, lit).Contains("PASS"), unlit.ToString());
        string relayTable = StationGrader.Readout(relay, lit, relayPassed: true, showOfflineLamp: true);
        Require(relayTable == string.Join(Environment.NewLine,
            "STATE INPUT EXPECTED RECEIVED       LAMP   RESULT",
            "A     True  False    False          [DARK] PASS",
            "B     False True     True           [LIT]  PASS",
            "[OFFLINE LAMP LIT]"), relayTable);
        var missingTechnique = await Check(runner, relay, "if False:\n    not relay_on\nprint(relay_on == False)", GradeOutcomeKind.RequirementNotMet);
        Require(StationGrader.DisplayFailure(missingTechnique) ==
            ("✗ Output text matched — stated requirement not met", missingTechnique.PlainEnglishNudge), missingTechnique.ToString());
        var deadRelay = await Check(runner, relay, "print(False)", GradeOutcomeKind.RequirementNotMet);
        Require(!deadRelay.PlainEnglishNudge.Contains("text matched"), deadRelay.ToString());
        var relayFailure = StationGrader.DisplayFailure(deadRelay);
        Require(relayFailure.Verdict == "✗ Check: 0 of 2 states matched" &&
            relayFailure.Coaching.StartsWith("Read relay_on each time so the result changes with the station input.", StringComparison.Ordinal),
            relayFailure.ToString());
    }

    private static GraderContract Contract(StationCase first, params StationCase[] others) =>
        new("harness", "Harness acceptance", "", Stated, TaskContractKind.OutputOnly, [first, .. others]);

    private static GraderContract TechniqueContract(string token) => Contract(new("Technique", "12")) with
    {
        Kind = TaskContractKind.RequiresTechnique,
        Techniques = [token]
    };

    private static async Task<GradeOutcome> Check(RadioRunner runner, GraderContract contract, string source, GradeOutcomeKind expected)
    {
        var grade = await StationGrader.CheckAsync(runner, contract, source);
        Require(grade.Kind == expected,
            $"{string.Join(", ", contract.Techniques)} {contract.Cases[0].Label}: expected {expected}, received {grade.Kind}\n{source}\n{grade}");
        return grade;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
