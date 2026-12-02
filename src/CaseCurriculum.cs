using System.Collections.Generic;
using System.Linq;

namespace Kestrel;

// Cases 02–04 curriculum data: concept framing, tasks, starters, grader contracts, choices,
// reference solutions and near-misses for every beat ID in CaseIds.
// Story framing comes from CaseStory.BeatFrame / BeatPayoff so narrative and pedagogy stay decoupled.
internal static class CaseCurriculum
{
    private const string SkillInput = "Input, Types & Formatting";
    private const string SkillBranch = "Comparisons & Branching";
    private const string SkillWhile = "While Loops";
    private const string SkillLists = "Lists & For Loops";
    private const string SkillFuncs = "Functions & Scope";
    private const string SkillMaps = "Dictionaries, Tuples & Sets";
    private const string SkillStrings = "String & List Operations";
    private const string SkillErrors = "Errors & Exceptions";
    private const string SkillModules = "Modules & Structured Data";
    private const string SkillClasses = "Classes & Objects";

    private static IReadOnlyDictionary<string, string> Map(params (string Key, string Value)[] pairs) =>
        pairs.ToDictionary(p => p.Key, p => p.Value);

    private static readonly CaseLabSpec Case02Lab = new(CaseIds.Case02, "Case 02 Lab · The Records Room",
    [
        new("c2.tally", BeatKind.Code, "Register tally",
            "input() always returns a string (str), even when the reader sends digits. Convert text to a whole number with int(...) before doing arithmetic so Python calculates instead of failing with TypeError or joining text.",
            "Two lines arrive from input(): line 1 is the total entries stamped in the register, and line 2 is the number of cancelled entries. Convert both with int(), subtract cancelled from total, and print the remaining count as an integer (int).",
            new("c2.tally", "Register tally",
                "Read total and cancelled entry counts from input() and print how many remain.",
                "Use int() to convert both inputs and print the remaining count as an integer (int), not a string.",
                TaskContractKind.RequiresTechniqueAndType,
                [
                    new("14 entries, 3 cancelled", "11") { Stdin = ["14", "3"] },
                    new("6 entries, 6 cancelled", "0") { Stdin = ["6", "6"] },
                    new("25 entries, 9 cancelled", "16") { Stdin = ["25", "9"] }
                ]) { Techniques = [Technique.IntCall], RequireType = "int" },
            "total = int(input())\ncancelled = int(input())\n# Subtract cancelled from total and print the integer result.\n",
            "total = input()\ncancelled = input()\n",
            [], false, SkillInput),

        new("c2.compare", BeatKind.Choice, "Types and comparisons",
            "Comparison operators (==, !=, <, <=, >, >=) evaluate to a Boolean (True or False). Because \"12\" (str) and 12 (int) have different types, == checks value compatibility without silently converting text into numbers.",
            "from_reader = \"12\"\nfrom_tally = 12\nprint(from_reader == from_tally)\n\nWhat does Python print, and why?",
            null, "", "",
            [
                new("True — because both hold the digits 12.", false,
                    "Python does not auto-convert strings to integers during ==. Text \"12\" (str) and number 12 (int) are different types, so == evaluates to False."),
                new("False — because \"12\" is a str and 12 is an int.", true,
                    "Correct. \"12\" is a string and 12 is an integer, so \"12\" == 12 evaluates to False. Convert text with int() before comparing numerically."),
                new("TypeError — because Python refuses to compare str and int with ==.", false,
                    "Ordering checks like < raise TypeError between str and int, but == and != safely compare any two values and return False or True.")
            ],
            false, SkillInput),

        new("c2.gate", BeatKind.Code, "Clearance gate",
            "Compound Boolean logic combines comparisons with and, or, and not. and requires both sides to be True, or succeeds if either side is True, and not flips a Boolean. Use parentheses when mixing and with or so the rule reads clearly.",
            "Three values are supplied for each register entry: punched (int), verified (bool), and sealed (bool). An entry clears the gate when (punched >= 1 or verified) and not sealed. Use a comparison, or, and, and not, and print the Boolean (bool) result.",
            new("c2.gate", "Clearance gate",
                "Evaluate whether a register entry clears the gate from punched, verified, and sealed.",
                "Use a comparison, and, or, and not, and print the resulting Boolean (bool) value.",
                TaskContractKind.RequiresTechniqueAndType,
                [
                    new("punched=2, verified=False, sealed=False", "True") { Inject = Map(("punched", "2"), ("verified", "False"), ("sealed", "False")) },
                    new("punched=0, verified=True, sealed=False", "True") { Inject = Map(("punched", "0"), ("verified", "True"), ("sealed", "False")) },
                    new("punched=2, verified=True, sealed=True", "False") { Inject = Map(("punched", "2"), ("verified", "True"), ("sealed", "True")) },
                    new("punched=0, verified=False, sealed=False", "False") { Inject = Map(("punched", "0"), ("verified", "False"), ("sealed", "False")) }
                ], RequireBoolType: true) { Techniques = [Technique.Comparison, Technique.And, Technique.Or, Technique.Not], RequireType = "bool" },
            "punched = 2\nverified = False\nsealed = False\n# Print the Boolean result of (punched >= 1 or verified) and not sealed.\n",
            "punched = 2\nverified = False\nsealed = False\n",
            [], false, SkillBranch),

        new("c2.sort", BeatKind.Code, "Slip classifier",
            "if, elif, and else pick exactly one branch from top to bottom. Python runs the first condition that is True and skips the remaining branches; else catches anything none of the earlier tests matched.",
            "Read one slip stamp from input(). Using if, elif, and else: print BOARDED when the stamp is \"PUNCHED\", print UNUSED when it is \"ISSUED\", and print UNKNOWN for anything else.",
            new("c2.sort", "Slip classifier",
                "Classify a slip stamp from input() into BOARDED, UNUSED, or UNKNOWN.",
                "Use if, elif, and else to print BOARDED for PUNCHED, UNUSED for ISSUED, and UNKNOWN otherwise.",
                TaskContractKind.RequiresTechnique,
                [
                    new("PUNCHED", "BOARDED") { Stdin = ["PUNCHED"] },
                    new("ISSUED", "UNUSED") { Stdin = ["ISSUED"] },
                    new("TORN", "UNKNOWN") { Stdin = ["TORN"] },
                    new("BLANK", "UNKNOWN") { Stdin = ["BLANK"] }
                ]) { Techniques = [Technique.IfElifElse] },
            "stamp = input()\nif stamp == \"PUNCHED\":\n    print(\"BOARDED\")\n# Add elif for \"ISSUED\" and else for everything else.\n",
            "stamp = input()\n",
            [], false, SkillBranch),

        new("c2.report", BeatKind.Code, "Formatted register line",
            "An f-string (f\"...\") inserts Python expressions inside {braces} directly into text, converting numbers automatically without manual str() calls.",
            "Three values are supplied: register (str), boarded (int), and unused (int). Using an f-string, print one summary line in this exact format: REGISTER <register>: <boarded> boarded, <unused> unused",
            new("c2.report", "Formatted register line",
                "Format register, boarded, and unused into a single station report line.",
                "Use an f-string to print REGISTER <register>: <boarded> boarded, <unused> unused.",
                TaskContractKind.RequiresTechnique,
                [
                    new("D8 · 3 boarded, 1 unused", "REGISTER D8: 3 boarded, 1 unused") { Inject = Map(("register", "'D8'"), ("boarded", "3"), ("unused", "1")) },
                    new("62 · 1 boarded, 0 unused", "REGISTER 62: 1 boarded, 0 unused") { Inject = Map(("register", "'62'"), ("boarded", "1"), ("unused", "0")) },
                    new("V4 · 3 boarded, 2 unused", "REGISTER V4: 3 boarded, 2 unused") { Inject = Map(("register", "'V4'"), ("boarded", "3"), ("unused", "2")) }
                ]) { Techniques = [Technique.FString] },
            "register = \"D8\"\nboarded = 3\nunused = 1\n# Print using an f-string: REGISTER D8: 3 boarded, 1 unused\n",
            "register = \"D8\"\nboarded = 3\nunused = 1\n",
            [], false, SkillInput),

        new("c2.poll", BeatKind.Code, "Sentinel tray poll",
            "A while loop repeats as long as its condition stays True. When reading a stream of unknown length, stop when a sentinel marker arrives—otherwise the loop will run past the end of input or spin forever.",
            "Independent transfer: the reader sends slip stamps one per line via input() until the sentinel \"END\" arrives. Using a while loop, read every line until \"END\", count how many lines equal \"PUNCHED\", and print that integer count.",
            new("c2.poll", "Sentinel tray poll",
                "Poll slip stamps from input() until END arrives and print how many were PUNCHED.",
                "Use a while loop to read lines until \"END\" and print the count of \"PUNCHED\" lines.",
                TaskContractKind.RequiresTechnique,
                [
                    new("2 punched of 3", "2") { Stdin = ["PUNCHED", "ISSUED", "PUNCHED", "END"] },
                    new("0 punched of 2", "0") { Stdin = ["ISSUED", "TORN", "END"] },
                    new("Immediate END", "0") { Stdin = ["END"] },
                    new("3 punched of 4", "3") { Stdin = ["PUNCHED", "PUNCHED", "PUNCHED", "ISSUED", "END"] }
                ]) { Techniques = [Technique.While] },
            "", "", [], true, SkillWhile),

        new("c2.recap", BeatKind.Recap, "Case 02 Recap",
            "You can now convert text with int(), compare values safely across types, combine conditions with and/or/not, branch with if/elif/else, format reports with f-strings, and poll streams with a while loop.",
            "Your records-room skills are ready for the flood dispatch registers and ticket checker.",
            null, "", "", [], false, SkillWhile)
    ], false);

    private static readonly CaseLabSpec Case03Lab = new(CaseIds.Case03, "Case 03 Lab · The Shutdown Investigation",
    [
        new("c3.slips", BeatKind.Code, "Ferry slip tray",
            "A list stores values in order. Index from 0 for the first item (slips[0]), use negative slicing like slips[-2:] to take a sublist from the end, and call .append(item) to add a new item to the end of the list.",
            "Two values are supplied: slips (a list of transfer strings) and extra (one new transfer string). Append extra to slips using .append(), print the first slip using list indexing, then print the last two slips using a slice.",
            new("c3.slips", "Ferry slip tray",
                "Append extra to slips, then print the first item and a slice of the last two items.",
                "Use .append(), list indexing, and slicing to print the first slip on line 1 and the last two slips on line 2.",
                TaskContractKind.RequiresTechnique,
                [
                    new("3 slips + 99", "58\n['71', '99']") { Inject = Map(("slips", "['58', '62', '71']"), ("extra", "'99'")) },
                    new("4 slips + 12", "44\n['91', '12']") { Inject = Map(("slips", "['44', '62', '84', '91']"), ("extra", "'12'")) }
                ]) { Techniques = [Technique.Append, Technique.ListIndex, Technique.Slice] },
            "slips = ['58', '62', '71']\nextra = '99'\n# 1. Append extra to slips.\n# 2. Print the first slip with indexing.\n# 3. Print the last two slips with a slice.\n",
            "slips = ['58', '62', '71']\nextra = '99'\n",
            [], false, SkillLists),

        new("c3.filter", BeatKind.Code, "Filter punched rows",
            "A for loop visits every item in a list one by one. Placing an if check inside the indented loop body lets you filter a batch without losing each row's original details.",
            "A list called tray is supplied with record strings. Using a for loop, inspect each entry and print \"MATCH \" followed by the full entry only when the entry starts with \"PUNCHED\".",
            new("c3.filter", "Filter punched rows",
                "Loop over tray and print MATCH plus each row that starts with PUNCHED.",
                "Use a for loop to print \"MATCH <entry>\" for every entry in tray starting with \"PUNCHED\".",
                TaskContractKind.RequiresTechnique,
                [
                    new("2 punched of 4", "MATCH PUNCHED ferry 62 dock\nMATCH PUNCHED ferry 62 boat")
                    {
                        Inject = Map(("tray", "['ISSUED bus fare', 'PUNCHED ferry 62 dock', 'UNMATCHED stub', 'PUNCHED ferry 62 boat']"))
                    },
                    new("2 punched of 3", "MATCH PUNCHED staff pass\nMATCH PUNCHED ferry 65 dock")
                    {
                        Inject = Map(("tray", "['PUNCHED staff pass', 'ISSUED van seat', 'PUNCHED ferry 65 dock']"))
                    },
                    new("1 punched at end", "MATCH PUNCHED ferry 71 boat")
                    {
                        Inject = Map(("tray", "['ISSUED fare', 'UNMATCHED half', 'PUNCHED ferry 71 boat']"))
                    }
                ]) { Techniques = [Technique.For] },
            "tray = ['ISSUED bus fare', 'PUNCHED ferry 62 dock', 'PUNCHED ferry 62 boat']\nfor entry in tray:\n    # Check if entry starts with \"PUNCHED\" and print \"MATCH\", entry\n    pass\n",
            "tray = ['ISSUED bus fare', 'PUNCHED ferry 62 dock', 'PUNCHED ferry 62 boat']\n",
            [], false, SkillLists),

        new("c3.match", BeatKind.Code, "Slip pairing function",
            "def creates a reusable function that accepts parameters and sends a result back to its caller with return. Testing a function across fresh inputs checks the rule itself rather than one hard-coded tray.",
            "Define a function match_slips(dock_slips, boat_slips) that takes two lists of slip strings and returns the integer count of distinct slip numbers appearing in BOTH dock_slips and boat_slips (do not double-count duplicates). The checker calls match_slips directly.",
            new("c3.match", "Slip pairing function",
                "Define match_slips(dock_slips, boat_slips) returning the unique count present in both lists.",
                "Define match_slips with def and return so it handles single matches, duplicates, zero matches, and multiple matches.",
                TaskContractKind.RequiresTechnique,
                [
                    new("One shared slip", "1") { After = "print(match_slips(['62', '71'], ['62', '99']))" },
                    new("Duplicate dock slip", "1") { After = "print(match_slips(['62', '62'], ['62']))" },
                    new("No shared slip", "0") { After = "print(match_slips(['62'], ['99']))" },
                    new("Two shared slips", "2") { After = "print(match_slips(['44', '62', '84'], ['84', '44', '99']))" }
                ]) { Techniques = [Technique.DefReturn] },
            "def match_slips(dock_slips, boat_slips):\n    counted = []\n    # Add each slip present in both lists once, then return len(counted).\n    return len(counted)\n",
            "def match_slips(dock_slips, boat_slips):\n    pass\n",
            [], false, SkillFuncs),

        new("c3.scope", BeatKind.Choice, "Return versus print and local scope",
            "print() writes characters to the screen; return hands a value back to the caller and ends the function. Variables assigned inside a function belong to its local scope and do not exist outside it.",
            "def count_pairs(dock, boat):\n    total = 0\n    for n in dock:\n        if n in boat:\n            total = total + 1\n    print(total)\n\nresult = count_pairs([\"62\"], [\"62\"])\nprint(\"Saved:\", result)\n\nWhat does the last line print, and what happens if you read total outside the function?",
            null, "", "",
            [
                new("Saved: 1 — and total equals 1 outside the function.", false,
                    "print(total) displays 1 on screen, but without return the call hands None back to result. Also, total is local to count_pairs and is not defined outside it."),
                new("Saved: None — and reading total outside raises NameError.", true,
                    "Correct. A function without a return statement returns None even when it calls print(). Local variables like total exist only while the function runs."),
                new("Saved: 1 — and reading total outside raises NameError.", false,
                    "You caught local scope, but check what result actually receives: print() writes output and does not return a value to the caller.")
            ],
            false, SkillFuncs),

        new("c3.tally", BeatKind.Code, "Tuple unpacking and dict tally",
            "A tuple groups fixed fields like (number, side), and tuple unpacking assigns each field straight to a name in a for loop: for number, side in stamps. A dictionary maps each key to a count or record.",
            "A list stamps of (number, side) tuples and a string target are supplied. Unpack each (number, side) tuple, ignore entries where side == \"void\", count valid entries per transfer number in a dictionary, and print the count for target (or 0 if target is absent).",
            new("c3.tally", "Tuple unpacking and dict tally",
                "Unpack (number, side) tuples, count non-void entries per transfer in a dict, and print target's count.",
                "Use tuple unpacking and a dictionary to count non-void stamps per number, then print the count for target (0 if missing).",
                TaskContractKind.RequiresTechnique,
                [
                    new("62 with one void skipped", "2")
                    {
                        Inject = Map(("stamps", "[('62', 'dock'), ('62', 'boat'), ('62', 'void'), ('99', 'boat')]"), ("target", "'62'"))
                    },
                    new("99 single boat stamp", "1")
                    {
                        Inject = Map(("stamps", "[('62', 'dock'), ('62', 'boat'), ('99', 'boat')]"), ("target", "'99'"))
                    },
                    new("Missing transfer 99", "0")
                    {
                        Inject = Map(("stamps", "[('44', 'dock'), ('44', 'void'), ('71', 'boat')]"), ("target", "'99'"))
                    }
                ]) { Techniques = [Technique.TupleUnpack, Technique.Dict] },
            "stamps = [('62', 'dock'), ('62', 'boat'), ('62', 'void'), ('99', 'boat')]\ntarget = '62'\ncounts = {}\nfor number, side in stamps:\n    # Skip side == 'void' and increment counts[number].\n    pass\n# Print counts.get(target, 0)\n",
            "stamps = [('62', 'dock'), ('62', 'boat'), ('62', 'void'), ('99', 'boat')]\ntarget = '62'\n",
            [], false, SkillMaps),

        new("c3.sets", BeatKind.Code, "Set deduplication and overlap",
            "A set stores unique items with no duplicates and supports fast overlap checks with & or .intersection(). Because sets have no fixed order, wrap the result in sorted(...) when printing a deterministic list.",
            "Two lists, dock_log and boat_log, are supplied with possible duplicate transfer numbers. Using sets, find the unique transfer numbers present in BOTH logs and print them as a sorted list.",
            new("c3.sets", "Set deduplication and overlap",
                "Deduplicate dock_log and boat_log with sets and print their sorted intersection.",
                "Use set() to find the transfer numbers shared by dock_log and boat_log, and print sorted(...) of the shared set.",
                TaskContractKind.RequiresTechnique,
                [
                    new("Two shared with duplicates", "['62', '84']")
                    {
                        Inject = Map(("dock_log", "['62', '62', '71', '84']"), ("boat_log", "['84', '62', '99', '62']"))
                    },
                    new("One shared", "['53']")
                    {
                        Inject = Map(("dock_log", "['44', '44', '53']"), ("boat_log", "['53', '53']"))
                    },
                    new("None shared", "[]")
                    {
                        Inject = Map(("dock_log", "['62', '71']"), ("boat_log", "['99']"))
                    }
                ]) { Techniques = [Technique.Set] },
            "dock_log = ['62', '62', '71', '84']\nboat_log = ['84', '62', '99', '62']\n# Convert both logs to sets, find their intersection, and print sorted(...).\n",
            "dock_log = ['62', '62', '71', '84']\nboat_log = ['84', '62', '99', '62']\n",
            [], false, SkillMaps),

        new("c3.parse", BeatKind.Code, "Copper tape timestamp parser",
            "String methods like .split() and .strip() turn raw station tape text into clean tokens, and a list comprehension builds a filtered, cleaned list in one readable expression.",
            "Independent transfer: a comma-separated string raw_log is supplied with irregular spaces and empty gaps between timestamps. Using .split(), .strip(), and a list comprehension, build and print a list of the cleaned non-empty timestamps in order.",
            new("c3.parse", "Copper tape timestamp parser",
                "Parse raw_log into a list of stripped, non-empty timestamps.",
                "Use .split(), .strip(), and a list comprehension to print the cleaned list of non-empty timestamps.",
                TaskContractKind.RequiresTechnique,
                [
                    new("Spaces and blank gap", "['00:12', '00:19', '00:24']") { Inject = Map(("raw_log", "' 00:12 ,  , 00:19 , 00:24 '")) },
                    new("Tight commas with gap", "['23:58', '23:59']") { Inject = Map(("raw_log", "'23:58,   ,23:59'")) },
                    new("All blank", "[]") { Inject = Map(("raw_log", "'  ,   '")) }
                ]) { Techniques = [Technique.Split, Technique.Strip, Technique.ListComp] },
            "", "", [], true, SkillStrings),

        new("c3.recap", BeatKind.Recap, "Case 03 Recap",
            "You can now index, slice, and filter lists with for loops, write multi-parameter functions with return values, unpack tuples into dictionaries, intersect sets, and clean raw text with split/strip comprehensions.",
            "You are ready to run the shutdown tray loop and repair confirmed_count.",
            null, "", "", [], false, SkillStrings)
    ], false);

    private static readonly CaseLabSpec Case04Lab = new(CaseIds.Case04, "Case 04 Lab · The Ridge Relay",
    [
        new("c4.salvage", BeatKind.Code, "Salvage numeric readings",
            "Damaged station logs can make int() raise ValueError. Wrapping only the risky conversion in try / except ValueError lets your script skip bad lines cleanly without hiding unrelated coding errors.",
            "A list called lines contains raw string readings, some corrupted. Loop over lines, convert each entry with int() inside try / except ValueError (do not use bare except: or except Exception:), skip corrupted entries, and print the integer sum of the valid readings.",
            new("c4.salvage", "Salvage numeric readings",
                "Sum valid integer strings in lines while catching ValueError on corrupted rows.",
                "Use try / except ValueError (no bare except: or except Exception:) to skip non-integers and print the total.",
                TaskContractKind.RequiresTechnique,
                [
                    new("Mixed valid and damaged", "25") { Inject = Map(("lines", "['12', 'BAD', '8', '??', '5']")) },
                    new("One valid reading", "41") { Inject = Map(("lines", "['---', '41', 'corrupt']")) },
                    new("All damaged", "0") { Inject = Map(("lines", "['err', 'nan']")) }
                ]) { Techniques = [Technique.ExceptValueError, Technique.NoBareExcept] },
            "lines = ['12', 'BAD', '8', '??', '5']\ntotal = 0\nfor item in lines:\n    try:\n        total += int(item)\n    # Catch ValueError and skip bad lines.\nprint(total)\n",
            "lines = ['12', 'BAD', '8', '??', '5']\n",
            [], false, SkillErrors),

        new("c4.keys", BeatKind.Code, "Missing record keys",
            "Looking up record[field] raises KeyError when field is absent. You can handle missing keys either with try / except KeyError or with record.get(field, default); catching KeyError explicitly keeps missing-data handling separate from real bugs.",
            "A dictionary record and a string field are supplied. Using try / except KeyError (do not use bare except: or except Exception:), print record[field] if the key exists, or print MISSING when KeyError occurs.",
            new("c4.keys", "Missing record keys",
                "Look up record[field] safely using try / except KeyError.",
                "Use try / except KeyError (no bare except: or except Exception:) and print record[field] or MISSING.",
                TaskContractKind.RequiresTechnique,
                [
                    new("Present status key", "OPEN") { Inject = Map(("record", "{'id': 'R4', 'status': 'OPEN'}"), ("field", "'status'")) },
                    new("Missing status key", "MISSING") { Inject = Map(("record", "{'id': 'R7'}"), ("field", "'status'")) },
                    new("Present line key", "copper") { Inject = Map(("record", "{'id': 'R9', 'line': 'copper'}"), ("field", "'line'")) }
                ]) { Techniques = [Technique.ExceptKeyError, Technique.NoBareExcept] },
            "record = {'id': 'R4', 'status': 'OPEN'}\nfield = 'status'\ntry:\n    print(record[field])\n# Catch KeyError and print \"MISSING\".\n",
            "record = {'id': 'R4', 'status': 'OPEN'}\nfield = 'status'\n",
            [], false, SkillErrors),

        new("c4.catch", BeatKind.Choice, "Specific handlers versus bare except",
            "Catching a specific exception type documents what failure you expect. A bare except: catches nearly everything—including NameError typos and KeyboardInterrupt—turning bugs into silent wrong answers.",
            "entry = {\"channel\": \"copper\", \"volts\": \"12\"}\ntry:\n    reading = int(entry[\"volts\"]) + ofset\nexcept:\n    reading = 0\nprint(reading)\n\noffset is misspelled as ofset (raising NameError). Why is the bare except: dangerous here?",
            null, "", "",
            [
                new("It catches the typo NameError and silently prints 0, hiding the bug as if the data were bad.", true,
                    "Correct. A bare except: catches NameError along with ValueError and masks a typo behind a fallback value. Catch only the specific exceptions your code expects."),
                new("It only catches ValueError and KeyError, so the typo still crashes the script.", false,
                    "A bare except: does not filter by exception type—it catches NameError too, so Python silently prints 0 instead of reporting the bug."),
                new("It stops int(entry[\"volts\"]) from converting \"12\" to an integer.", false,
                    "int(\"12\") succeeds normally. The problem occurs right after when Python evaluates misspelled ofset and the bare except: swallows the NameError.")
            ],
            false, SkillErrors),

        new("c4.packet", BeatKind.Code, "Decode JSON relay packet",
            "Python's standard library includes the json module. import json and call json.loads(text) to turn a JSON payload string into native Python dictionaries, lists, numbers, and strings—including HTTP-style status codes such as 200 or 503.",
            "A JSON string raw_packet is supplied with keys \"status\", \"node\", and \"signal\". Import json, parse raw_packet with json.loads(), and print \"OK <node>: <signal>\" when status == 200, or \"ERR <status>: <node>\" for any other status code.",
            new("c4.packet", "Decode JSON relay packet",
                "Decode raw_packet with json.loads() and format an OK or ERR line from its status code.",
                "Use import json and json.loads() to print \"OK <node>: <signal>\" on status 200 or \"ERR <status>: <node>\" otherwise.",
                TaskContractKind.RequiresTechnique,
                [
                    new("200 ridge-hut LIVE", "OK ridge-hut: LIVE") { Inject = Map(("raw_packet", "'{\"status\": 200, \"node\": \"ridge-hut\", \"signal\": \"LIVE\"}'")) },
                    new("503 valley-drum", "ERR 503: valley-drum") { Inject = Map(("raw_packet", "'{\"status\": 503, \"node\": \"valley-drum\", \"signal\": \"OFFLINE\"}'")) },
                    new("404 dock-box", "ERR 404: dock-box") { Inject = Map(("raw_packet", "'{\"status\": 404, \"node\": \"dock-box\", \"signal\": \"NONE\"}'")) }
                ]) { Techniques = [Technique.ImportJson] },
            "import json\nraw_packet = '{\"status\": 200, \"node\": \"ridge-hut\", \"signal\": \"LIVE\"}'\n# Parse raw_packet with json.loads() and check data[\"status\"] == 200.\n",
            "import json\nraw_packet = '{\"status\": 200, \"node\": \"ridge-hut\", \"signal\": \"LIVE\"}'\n",
            [], false, SkillModules),

        new("c4.record", BeatKind.Code, "SignalRecord class",
            "A class bundles data attributes and the methods that operate on them into a reusable blueprint. __init__(self, ...) sets up each new instance's attributes on self, and methods read those attributes through self.",
            "Define a class SignalRecord with __init__(self, channel, timestamp, verified) storing self.channel, self.timestamp, and self.verified, plus a method summary(self) returning \"<channel>@<timestamp> [OK]\" when verified is True or \"<channel>@<timestamp> [UNVERIFIED]\" when False. The checker instantiates SignalRecord and calls summary().",
            new("c4.record", "SignalRecord class",
                "Define SignalRecord with __init__ attributes and a summary() method.",
                "Define class SignalRecord with __init__(self, channel, timestamp, verified) and method summary(self).",
                TaskContractKind.RequiresTechnique,
                [
                    new("Verified copper record", "copper 23:59 copper@23:59 [OK]")
                    {
                        After = "rec = SignalRecord('copper', '23:59', True)\nprint(rec.channel, rec.timestamp, rec.summary())"
                    },
                    new("Unverified drum record", "drum 23:58 drum@23:58 [UNVERIFIED]")
                    {
                        After = "rec = SignalRecord('drum', '23:58', False)\nprint(rec.channel, rec.timestamp, rec.summary())"
                    },
                    new("Verified ferry record", "True ferry@00:12 [OK]")
                    {
                        After = "rec = SignalRecord('ferry', '00:12', True)\nprint(rec.verified, rec.summary())"
                    }
                ]) { Techniques = [Technique.ClassInit, Technique.Method] },
            "class SignalRecord:\n    def __init__(self, channel, timestamp, verified):\n        self.channel = channel\n        self.timestamp = timestamp\n        self.verified = verified\n\n    def summary(self):\n        # Return \"<channel>@<timestamp> [OK]\" or \"[UNVERIFIED]\"\n        pass\n",
            "class SignalRecord:\n    pass\n",
            [], false, SkillClasses),

        new("c4.request", BeatKind.Code, "Offline station request & config",
            "Real services separate secret keys from source code using environment variables (os.environ.get(...)) and exchange structured request/response dictionaries containing params, headers, and status codes (200 OK, 401 Unauthorized, 404 Not Found).",
            "Three values are supplied: channel (str), limit (int), and archive (dict mapping channel names to counts). Import os, read KESTREL_TOKEN from os.environ using .get(), build a request dict with \"params\" and \"headers\" (carrying the token), then build an offline response dict (status 401 / \"UNAUTHORIZED\" if token is empty; 404 / \"NOT FOUND\" if channel not in archive; else 200 / \"<channel> <count> (limit <limit>)\") and print \"<status> <body>\".",
            new("c4.request", "Offline station request & config",
                "Read KESTREL_TOKEN via os.environ.get(), build a request/response dict pair, and print status and body.",
                "Use import os, .get(), and dicts to read KESTREL_TOKEN, build request/response dicts, and print \"<status> <body>\".",
                TaskContractKind.RequiresTechnique,
                [
                    new("200 authorized copper", "200 copper 7 (limit 5)")
                    {
                        Inject = Map(("channel", "'copper'"), ("limit", "5"), ("archive", "{'copper': 7, 'drum': 3}")),
                        Env = Map(("KESTREL_TOKEN", "K4-98"))
                    },
                    new("404 unknown channel", "404 NOT FOUND")
                    {
                        Inject = Map(("channel", "'ferry'"), ("limit", "2"), ("archive", "{'copper': 7, 'drum': 3}")),
                        Env = Map(("KESTREL_TOKEN", "K4-98"))
                    },
                    new("401 missing token", "401 UNAUTHORIZED")
                    {
                        Inject = Map(("channel", "'drum'"), ("limit", "4"), ("archive", "{'copper': 7, 'drum': 3}"))
                    }
                ]) { Techniques = [Technique.ImportOs, Technique.Dict, Technique.DictGet] },
            "import os\nchannel = 'copper'\nlimit = 5\narchive = {'copper': 7, 'drum': 3}\ntoken = os.environ.get('KESTREL_TOKEN', '')\nrequest = {'params': {'channel': channel, 'limit': limit}, 'headers': {'X-Station-Key': token}}\n# Build response = {'status': ..., 'body': ...} and print status and body.\n",
            "import os\nchannel = 'copper'\nlimit = 5\narchive = {'copper': 7, 'drum': 3}\n",
            [], false, SkillModules),

        new("c4.dossier", BeatKind.Code, "Ridge dossier synthesizer",
            "Real Python scripts combine modules, classes, loops, and specific exception handlers into one cohesive pipeline that turns messy external data into clean output without crashing.",
            "Independent transfer: a list raw_records of JSON strings is supplied. Import json, define a class DossierEntry with __init__(self, channel, reading) and method line(self) returning \"<channel>:<reading>\". Parse each string with json.loads(), convert data[\"reading\"] with int(), skip any record raising json.JSONDecodeError, ValueError, or KeyError using specific except clauses (no bare except: or except Exception:), print each valid entry's .line(), and finish with \"VALID=<n> SKIPPED=<m>\".",
            new("c4.dossier", "Ridge dossier synthesizer",
                "Decode raw_records into DossierEntry instances, skipping malformed records with specific excepts, and print a summary.",
                "Use import json, a class with __init__ and a method, and specific excepts (no bare except:) to print each valid line then VALID=<n> SKIPPED=<m>.",
                TaskContractKind.RequiresTechnique,
                [
                    new("2 valid, 3 corrupted", "copper:14\nrelay:9\nVALID=2 SKIPPED=3")
                    {
                        Inject = Map(("raw_records", "['{\"channel\": \"copper\", \"reading\": \"14\"}', '{broken', '{\"channel\": \"drum\"}', '{\"channel\": \"ferry\", \"reading\": \"bad\"}', '{\"channel\": \"relay\", \"reading\": 9}']"))
                    },
                    new("2 valid, 0 corrupted", "dock:62\nboat:62\nVALID=2 SKIPPED=0")
                    {
                        Inject = Map(("raw_records", "['{\"channel\": \"dock\", \"reading\": 62}', '{\"channel\": \"boat\", \"reading\": \"62\"}']"))
                    },
                    new("0 valid, 2 corrupted", "VALID=0 SKIPPED=2")
                    {
                        Inject = Map(("raw_records", "['not-json', '{\"reading\": 5}']"))
                    }
                ]) { Techniques = [Technique.ImportJson, Technique.ClassInit, Technique.Method, Technique.NoBareExcept] },
            "", "", [], true, SkillClasses),

        new("c4.recap", BeatKind.Recap, "Case 04 Recap",
            "You can now handle specific exceptions without hiding bugs, decode JSON packets, read environment configuration with os.environ, build classes with methods, and synthesize resilient end-to-end pipelines.",
            "You are ready to test your checker on new records and author your standalone finale mystery.",
            null, "", "", [], false, SkillClasses)
    ], false);

    private static readonly CaseLabSpec Extra02Lab = new(CaseIds.Extra02, "Extra Credit 02 · Sealed Ledger Audit",
    [
        new("ec2.audit", BeatKind.Code, "Sealed Ledger Audit",
            "Harder independent application: combine a sentinel while loop, type-safe int() conversion, compound conditions, and formatted output over a full batch of carbon slips.",
            "Read carbon slips from input() in pairs inside a while loop until line 1 is \"SEAL\". For each slip before \"SEAL\", line 1 is the status and line 2 is the passenger count (digits). Convert the count with int(). A slip is verified only when status == \"PUNCHED\" and count >= 1 and count <= 4; every other slip is flagged. After \"SEAL\", print: VERIFIED=<v> PASSENGERS=<p> FLAGGED=<f>",
            new("ec2.audit", "Sealed Ledger Audit",
                "Audit paired status/count lines from input() until SEAL and print VERIFIED, PASSENGERS, and FLAGGED totals.",
                "Use while, int(), comparisons, and and to audit paired inputs until \"SEAL\" and print VERIFIED=<v> PASSENGERS=<p> FLAGGED=<f>.",
                TaskContractKind.RequiresTechnique,
                [
                    new("Mixed batch of 4", "VERIFIED=2 PASSENGERS=3 FLAGGED=2") { Stdin = ["PUNCHED", "2", "ISSUED", "1", "PUNCHED", "9", "PUNCHED", "1", "SEAL"] },
                    new("All flagged", "VERIFIED=0 PASSENGERS=0 FLAGGED=2") { Stdin = ["ALTERED", "2", "PUNCHED", "0", "SEAL"] },
                    new("Single valid slip", "VERIFIED=1 PASSENGERS=4 FLAGGED=0") { Stdin = ["PUNCHED", "4", "SEAL"] },
                    new("Empty batch", "VERIFIED=0 PASSENGERS=0 FLAGGED=0") { Stdin = ["SEAL"] }
                ]) { Techniques = [Technique.While, Technique.IntCall, Technique.Comparison, Technique.And] },
            "", "", [], true, SkillWhile)
    ], true, CaseIds.CarbonSeal,
        Corrective: new("ec2.drill", BeatKind.Code, "Audit drill · Range loop",
            "Isolate the loop and range test first: read lines until \"DONE\", convert each line with int(), and count values between 1 and 4 inclusive.",
            "Read lines from input() in a while loop until \"DONE\". Convert each non-sentinel line with int(), count how many numbers satisfy n >= 1 and n <= 4, and print that count.",
            new("ec2.drill", "Audit drill · Range loop",
                "Count integers between 1 and 4 inclusive read from input() until DONE.",
                "Use while, int(), comparisons, and and to count numbers from 1 to 4 until \"DONE\".",
                TaskContractKind.RequiresTechnique,
                [
                    new("2 in range of 4", "2") { Stdin = ["2", "0", "5", "4", "DONE"] },
                    new("Both in range", "2") { Stdin = ["1", "3", "DONE"] },
                    new("Immediate DONE", "0") { Stdin = ["DONE"] }
                ]) { Techniques = [Technique.While, Technique.IntCall, Technique.Comparison, Technique.And] },
            "count = 0\nline = input()\nwhile line != \"DONE\":\n    n = int(line)\n    # If n >= 1 and n <= 4, add 1 to count.\n    line = input()\nprint(count)\n",
            "count = 0\n",
            [], false, SkillWhile),
        FreshCheck: new("ec2.fresh", BeatKind.Code, "Fresh check · Carton seal audit",
            "A different batch using the same skills. Passing awards the exact same Carbon Seal Stamp clue.",
            "Read carton records from input() in pairs inside a while loop until line 1 is \"STOP\". For each carton before \"STOP\", line 1 is the seal state and line 2 is the slip count (digits). Convert the count with int(). A carton passes when seal == \"INTACT\" and slips >= 2 and slips <= 10; any other carton is held. After \"STOP\", print: PASSED=<p> SLIPS=<s> HELD=<h>",
            new("ec2.fresh", "Fresh check · Carton seal audit",
                "Audit paired seal/count lines from input() until STOP and print PASSED, SLIPS, and HELD totals.",
                "Use while, int(), comparisons, and and to audit paired inputs until \"STOP\" and print PASSED=<p> SLIPS=<s> HELD=<h>.",
                TaskContractKind.RequiresTechnique,
                [
                    new("Mixed batch of 4", "PASSED=2 SLIPS=15 HELD=2") { Stdin = ["INTACT", "5", "SMUDGED", "4", "INTACT", "1", "INTACT", "10", "STOP"] },
                    new("All held", "PASSED=0 SLIPS=0 HELD=2") { Stdin = ["MISSING", "3", "INTACT", "12", "STOP"] },
                    new("Empty batch", "PASSED=0 SLIPS=0 HELD=0") { Stdin = ["STOP"] }
                ]) { Techniques = [Technique.While, Technique.IntCall, Technique.Comparison, Technique.And] },
            "", "", [], true, SkillWhile));

    private static readonly CaseLabSpec Extra03Lab = new(CaseIds.Extra03, "Extra Credit 03 · Dual-Channel Signal Correlator",
    [
        new("ec3.correlate", BeatKind.Code, "Dual-Channel Signal Correlator",
            "Harder independent application: parse two raw station logs into dictionaries, compare their timestamp sets, and return a structured correlation report from a reusable function.",
            "Define correlate_logs(copper_raw, drum_raw). Each argument is a comma-separated string of \"TIME=TAG\" entries with possible extra spaces or blank items. Split and strip entries into dictionaries for each channel, use sets to find shared timestamps and copper-only timestamps, and return a dict with \"shared\": sorted list of (time, copper_tag, drum_tag) tuples and \"copper_only\": sorted list of (time, copper_tag) tuples.",
            new("ec3.correlate", "Dual-Channel Signal Correlator",
                "Define correlate_logs(copper_raw, drum_raw) returning sorted shared and copper_only tuples.",
                "Use def/return, .split(), .strip(), dicts, and sets to return {\"shared\": [...], \"copper_only\": [...]}.",
                TaskContractKind.RequiresTechnique,
                [
                    new("Overlap plus two live timestamps", "[('23:58', 'VOICE', 'COUGH')]\n[('00:12', 'FERRY'), ('23:59', 'SPEECH')]")
                    {
                        After = "r = correlate_logs(' 23:58=VOICE , 23:59=SPEECH , 00:12=FERRY ', ' 23:58=COUGH , 00:05=HUM ')\nprint(r['shared'])\nprint(r['copper_only'])"
                    },
                    new("Duplicates and full overlap", "[('00:01', 'CALL', 'DRUM'), ('23:58', 'LIVE', 'TAPE')]\n[]")
                    {
                        After = "r = correlate_logs('23:58=LIVE,  , 23:58=LIVE, 00:01=CALL', '00:01=DRUM, 23:58=TAPE')\nprint(r['shared'])\nprint(r['copper_only'])"
                    },
                    new("No shared timestamps", "[]\n[('00:14', 'PING')]")
                    {
                        After = "r = correlate_logs(' 00:14=PING ', ' 23:58=COUGH ')\nprint(r['shared'])\nprint(r['copper_only'])"
                    }
                ]) { Techniques = [Technique.DefReturn, Technique.Set, Technique.Dict, Technique.Split, Technique.Strip] },
            "", "", [], true, SkillStrings)
    ], true, CaseIds.TimingSheet,
        Corrective: new("ec3.drill", BeatKind.Code, "Correlator drill · Tag parser",
            "Isolate the string-to-dictionary parsing step first: split on commas, skip empty fragments, split each pair on \"=\", and strip whitespace from both halves.",
            "Define parse_tags(raw) taking a comma-separated string of \"TIME=TAG\" entries with extra spaces or blanks. Using .split(), .strip(), and a dict, return a dictionary mapping each cleaned time to its cleaned tag.",
            new("ec3.drill", "Correlator drill · Tag parser",
                "Define parse_tags(raw) returning a cleaned {time: tag} dictionary.",
                "Use def/return, .split(), .strip(), and a dict to parse \"TIME=TAG\" items into a dictionary.",
                TaskContractKind.RequiresTechnique,
                [
                    new("Two entries with blanks", "[('00:12', 'FERRY'), ('23:58', 'VOICE')]") { After = "print(sorted(parse_tags(' 23:58=VOICE ,  , 00:12 = FERRY ').items()))" },
                    new("Single entry", "[('23:59', 'LIVE')]") { After = "print(sorted(parse_tags('23:59=LIVE').items()))" },
                    new("Empty string", "[]") { After = "print(sorted(parse_tags(' , ').items()))" }
                ]) { Techniques = [Technique.DefReturn, Technique.Dict, Technique.Split, Technique.Strip] },
            "def parse_tags(raw):\n    result = {}\n    for part in raw.split(','):\n        part = part.strip()\n        if part:\n            # Split part on '=' and store stripped key/value in result.\n            pass\n    return result\n",
            "def parse_tags(raw):\n    pass\n",
            [], false, SkillStrings),
        FreshCheck: new("ec3.fresh", BeatKind.Code, "Fresh check · Manifest correlator",
            "A different log format using the same skills. Passing awards the exact same Calibrated Tape Timing Sheet clue.",
            "Define correlate_manifests(dock_raw, boat_raw). Each argument is a semicolon-separated (\";\") string of \"SLIP=TIME\" entries with possible extra spaces or blanks. Using .split(), .strip(), dicts, and sets, return a dict with \"confirmed\": sorted list of (slip, dock_time, boat_time) tuples for slips in both manifests, and \"dock_only\": sorted list of (slip, dock_time) tuples for slips only in dock_raw.",
            new("ec3.fresh", "Fresh check · Manifest correlator",
                "Define correlate_manifests(dock_raw, boat_raw) returning sorted confirmed and dock_only tuples.",
                "Use def/return, .split(), .strip(), dicts, and sets to return {\"confirmed\": [...], \"dock_only\": [...]}.",
                TaskContractKind.RequiresTechnique,
                [
                    new("62 confirmed, 71 dock-only", "[('62', '00:12', '00:12')]\n[('71', '00:19')]")
                    {
                        After = "r = correlate_manifests(' 62=00:12 ;  ; 71=00:19 ', ' 62=00:12 ; 99=00:25 ')\nprint(r['confirmed'])\nprint(r['dock_only'])"
                    },
                    new("Two confirmed", "[('44', '23:50', '23:51'), ('62', '00:12', '00:12')]\n[]")
                    {
                        After = "r = correlate_manifests('62=00:12;44=23:50', '44=23:51;62=00:12')\nprint(r['confirmed'])\nprint(r['dock_only'])"
                    },
                    new("None confirmed", "[]\n[('84', '00:30')]")
                    {
                        After = "r = correlate_manifests(' 84=00:30 ', ' 99=00:40 ')\nprint(r['confirmed'])\nprint(r['dock_only'])"
                    }
                ]) { Techniques = [Technique.DefReturn, Technique.Set, Technique.Dict, Technique.Split, Technique.Strip] },
            "", "", [], true, SkillStrings));

    private static readonly CaseLabSpec Extra04Lab = new(CaseIds.Extra04, "Extra Credit 04 · Unredacted Circuit Diagnostic",
    [
        new("ec4.diagnostic", BeatKind.Code, "Unredacted Circuit Diagnostic",
            "Harder independent application: build a diagnostic class that ingests a corrupted multi-record JSON relay archive using specific exception handlers and produces a deterministic report.",
            "Import json and define class CircuitDiagnostic with: __init__(self); ingest(self, raw_lines) parsing each JSON line for \"circuit\", int(\"voltage\"), and \"patched\" (bool), skipping malformed JSON, missing keys, or bad voltage via specific excepts (no bare except: or except Exception:) while counting corrupted lines; and report(self) returning sorted lines \"<circuit>: <voltage>V PATCHED\" (or CLEAN) followed by \"CIRCUITS=<valid> CORRUPTED=<bad>\".",
            new("ec4.diagnostic", "Unredacted Circuit Diagnostic",
                "Define CircuitDiagnostic with __init__, ingest(raw_lines), and report() over corrupted JSON lines.",
                "Use import json, a class with __init__ and methods, and specific excepts (no bare except:) to ingest records and return the formatted report.",
                TaskContractKind.RequiresTechnique,
                [
                    new("2 valid, 3 corrupted", "copper-2: 12V PATCHED\ndrum-1: 5V CLEAN\nCIRCUITS=2 CORRUPTED=3")
                    {
                        After = "d = CircuitDiagnostic()\nd.ingest(['{\"circuit\": \"copper-2\", \"voltage\": 12, \"patched\": true}', '{bad json', '{\"circuit\": \"drum-1\", \"voltage\": \"short\", \"patched\": false}', '{\"circuit\": \"relay-4\", \"patched\": false}', '{\"circuit\": \"drum-1\", \"voltage\": \"5\", \"patched\": false}'])\nprint(d.report())"
                    },
                    new("2 valid, 0 corrupted", "phone-1: 9V PATCHED\nspeaker-3: 0V CLEAN\nCIRCUITS=2 CORRUPTED=0")
                    {
                        After = "d = CircuitDiagnostic()\nd.ingest(['{\"circuit\": \"phone-1\", \"voltage\": 9, \"patched\": true}', '{\"circuit\": \"speaker-3\", \"voltage\": 0, \"patched\": false}'])\nprint(d.report())"
                    },
                    new("0 valid, 2 corrupted", "CIRCUITS=0 CORRUPTED=2")
                    {
                        After = "d = CircuitDiagnostic()\nd.ingest(['not json', '{}'])\nprint(d.report())"
                    }
                ]) { Techniques = [Technique.ImportJson, Technique.ClassInit, Technique.Method, Technique.NoBareExcept] },
            "", "", [], true, SkillClasses)
    ], true, CaseIds.WiringDossier,
        Corrective: new("ec4.drill", BeatKind.Code, "Diagnostic drill · Safe record ingest",
            "Isolate safe single-record JSON ingestion inside a class before building the full multi-line report.",
            "Import json and define class LineArchive with __init__(self) initializing self.valid = [] and self.skipped = 0, and method add_json(self, raw) that decodes raw with json.loads(), extracts data[\"circuit\"] and int(data[\"voltage\"]), appends (circuit, voltage) to self.valid, or increments self.skipped on json.JSONDecodeError, ValueError, or KeyError (no bare except: or except Exception:).",
            new("ec4.drill", "Diagnostic drill · Safe record ingest",
                "Define LineArchive with __init__ and add_json(raw) collecting valid (circuit, voltage) tuples and counting skipped records.",
                "Use import json, class with __init__ and add_json(), and specific excepts (no bare except:).",
                TaskContractKind.RequiresTechnique,
                [
                    new("1 valid, 3 skipped", "[('copper-2', 12)]\n3")
                    {
                        After = "a = LineArchive()\nfor s in ['{\"circuit\": \"copper-2\", \"voltage\": \"12\"}', '{bad', '{\"circuit\": \"x\"}', '{\"circuit\": \"y\", \"voltage\": \"bad\"}']:\n    a.add_json(s)\nprint(a.valid)\nprint(a.skipped)"
                    },
                    new("2 valid, 0 skipped", "[('a', 5), ('b', 9)]\n0")
                    {
                        After = "a = LineArchive()\na.add_json('{\"circuit\": \"a\", \"voltage\": 5}')\na.add_json('{\"circuit\": \"b\", \"voltage\": \"9\"}')\nprint(a.valid)\nprint(a.skipped)"
                    }
                ]) { Techniques = [Technique.ImportJson, Technique.ClassInit, Technique.Method, Technique.NoBareExcept] },
            "import json\n\nclass LineArchive:\n    def __init__(self):\n        self.valid = []\n        self.skipped = 0\n\n    def add_json(self, raw):\n        try:\n            data = json.loads(raw)\n            # Append (data['circuit'], int(data['voltage'])) to self.valid.\n        except (json.JSONDecodeError, ValueError, KeyError):\n            self.skipped += 1\n",
            "import json\n\nclass LineArchive:\n    pass\n",
            [], false, SkillClasses),
        FreshCheck: new("ec4.fresh", BeatKind.Code, "Fresh check · Relay junction audit",
            "A different archive schema using the same skills. Passing awards the exact same Master Wiring Dossier clue.",
            "Import json and define class RelayAudit with: __init__(self); load(self, raw_records) decoding each JSON string for \"junction\", int(\"amps\"), and \"bypass\" (bool), skipping malformed JSON, missing keys, or bad amps using specific excepts (no bare except: or except Exception:) while counting rejected lines; and summary(self) returning sorted lines \"<junction>: <amps>A BYPASS\" (or NORMAL) followed by \"OK=<valid> REJECTED=<bad>\".",
            new("ec4.fresh", "Fresh check · Relay junction audit",
                "Define RelayAudit with __init__, load(raw_records), and summary() over corrupted JSON junction records.",
                "Use import json, a class with __init__ and methods, and specific excepts (no bare except:) to load records and return the summary.",
                TaskContractKind.RequiresTechnique,
                [
                    new("2 valid, 2 rejected", "j1: 4A BYPASS\nj3: 2A NORMAL\nOK=2 REJECTED=2")
                    {
                        After = "r = RelayAudit()\nr.load(['{\"junction\": \"j3\", \"amps\": \"2\", \"bypass\": false}', 'bad{', '{\"junction\": \"j1\", \"amps\": 4, \"bypass\": true}', '{\"junction\": \"j2\", \"amps\": \"err\", \"bypass\": false}'])\nprint(r.summary())"
                    },
                    new("1 valid, 1 rejected", "hut-main: 6A NORMAL\nOK=1 REJECTED=1")
                    {
                        After = "r = RelayAudit()\nr.load(['{\"junction\": \"hut-main\", \"amps\": 6, \"bypass\": false}', '{\"amps\": 1}'])\nprint(r.summary())"
                    },
                    new("0 valid, 1 rejected", "OK=0 REJECTED=1")
                    {
                        After = "r = RelayAudit()\nr.load(['not-json'])\nprint(r.summary())"
                    }
                ]) { Techniques = [Technique.ImportJson, Technique.ClassInit, Technique.Method, Technique.NoBareExcept] },
            "", "", [], true, SkillClasses));

    public static CaseLabSpec Lab(string caseId) => caseId switch
    {
        CaseIds.Case02 => Case02Lab,
        CaseIds.Case03 => Case03Lab,
        CaseIds.Case04 => Case04Lab,
        CaseIds.Extra02 => Extra02Lab,
        CaseIds.Extra03 => Extra03Lab,
        CaseIds.Extra04 => Extra04Lab,
        _ => new(caseId, "Unknown lab", [], false)
    };

    /// <summary>Graded beat IDs that must all be in CompletedExercises for the core lab to count as complete.</summary>
    public static string[] RequiredBeats(string caseId) =>
        Lab(caseId).Beats.Where(b => b.Kind is BeatKind.Code or BeatKind.Choice).Select(b => b.Id).ToArray();

    /// <summary>All graded Code beats across core labs, extra credit, corrective drills, and fresh checks.</summary>
    internal static IEnumerable<LabBeat> AllCodeBeats()
    {
        foreach (string id in new[] { CaseIds.Case02, CaseIds.Case03, CaseIds.Case04, CaseIds.Extra02, CaseIds.Extra03, CaseIds.Extra04 })
        {
            var lab = Lab(id);
            foreach (var beat in lab.Beats) if (beat.Kind == BeatKind.Code) yield return beat;
            if (lab.Corrective is { Kind: BeatKind.Code }) yield return lab.Corrective;
            if (lab.FreshCheck is { Kind: BeatKind.Code }) yield return lab.FreshCheck;
        }
    }

    internal static LabBeat? FindBeat(string beatId)
    {
        foreach (string id in new[] { CaseIds.Case02, CaseIds.Case03, CaseIds.Case04, CaseIds.Extra02, CaseIds.Extra03, CaseIds.Extra04 })
        {
            var lab = Lab(id);
            var hit = lab.Beats.FirstOrDefault(b => b.Id == beatId);
            if (hit != null) return hit;
            if (lab.Corrective?.Id == beatId) return lab.Corrective;
            if (lab.FreshCheck?.Id == beatId) return lab.FreshCheck;
        }
        return null;
    }

    /// <summary>At least two equivalent correct solutions in distinct valid Python styles for every graded Code beat.</summary>
    internal static readonly IReadOnlyDictionary<string, string[]> ReferenceSolutions = new Dictionary<string, string[]>
    {
        ["c2.tally"] =
        [
            "total = int(input())\ncancelled = int(input())\nprint(total - cancelled)",
            "first = input()\nsecond = input()\nremaining = int(first) - int(second)\nprint(remaining)"
        ],
        ["c2.gate"] =
        [
            "print((punched >= 1 or verified) and not sealed)",
            "punched = 0\nverified = False\nsealed = False\nready = punched > 0 or verified\nopen_gate = not sealed\nprint(ready and open_gate)"
        ],
        ["c2.sort"] =
        [
            "stamp = input()\nif stamp == 'PUNCHED':\n    print('BOARDED')\nelif stamp == 'ISSUED':\n    print('UNUSED')\nelse:\n    print('UNKNOWN')",
            "code = input()\nif code == \"ISSUED\":\n    verdict = \"UNUSED\"\nelif code == \"PUNCHED\":\n    verdict = \"BOARDED\"\nelse:\n    verdict = \"UNKNOWN\"\nprint(verdict)"
        ],
        ["c2.report"] =
        [
            "print(f'REGISTER {register}: {boarded} boarded, {unused} unused')",
            "register = 'X'\nboarded = 0\nunused = 0\nline = f\"REGISTER {register}: {boarded} boarded, {unused} unused\"\nprint(line)"
        ],
        ["c2.poll"] =
        [
            "count = 0\nline = input()\nwhile line != 'END':\n    if line == 'PUNCHED':\n        count += 1\n    line = input()\nprint(count)",
            "punched = 0\nwhile True:\n    row = input()\n    if row == 'END':\n        break\n    if row == 'PUNCHED':\n        punched = punched + 1\nprint(punched)"
        ],
        ["c3.slips"] =
        [
            "slips.append(extra)\nprint(slips[0])\nprint(slips[-2:])",
            "slips = []\nextra = ''\nslips.append(extra)\nfirst = slips[0]\ntail = slips[len(slips) - 2:]\nprint(first)\nprint(tail)"
        ],
        ["c3.filter"] =
        [
            "for entry in tray:\n    if entry.startswith('PUNCHED'):\n        print('MATCH', entry)",
            "tray = []\nfor row in tray:\n    if row[:7] == 'PUNCHED':\n        print(f'MATCH {row}')"
        ],
        ["c3.match"] =
        [
            "def match_slips(dock_slips, boat_slips):\n    counted = []\n    for slip in dock_slips:\n        if slip in boat_slips and slip not in counted:\n            counted.append(slip)\n    return len(counted)",
            "def match_slips(dock_slips, boat_slips):\n    return len(set(dock_slips) & set(boat_slips))"
        ],
        ["c3.tally"] =
        [
            "counts = {}\nfor number, side in stamps:\n    if side != 'void':\n        counts[number] = counts.get(number, 0) + 1\nprint(counts.get(target, 0))",
            "stamps = []\ntarget = ''\ntally = {}\nfor num, tag in stamps:\n    if tag == 'void':\n        continue\n    if num in tally:\n        tally[num] += 1\n    else:\n        tally[num] = 1\nprint(tally[target] if target in tally else 0)"
        ],
        ["c3.sets"] =
        [
            "shared = set(dock_log) & set(boat_log)\nprint(sorted(shared))",
            "dock_log = []\nboat_log = []\ncommon = set(dock_log).intersection(set(boat_log))\nprint(sorted(common))"
        ],
        ["c3.parse"] =
        [
            "cleaned = [part.strip() for part in raw_log.split(',') if part.strip()]\nprint(cleaned)",
            "raw_log = ''\ntokens = [item.strip() for item in raw_log.split(',')]\nprint([t for t in tokens if len(t) > 0])"
        ],
        ["c4.salvage"] =
        [
            "total = 0\nfor item in lines:\n    try:\n        total += int(item)\n    except ValueError:\n        pass\nprint(total)",
            "lines = []\nvalid = []\nfor raw in lines:\n    try:\n        valid.append(int(raw))\n    except ValueError:\n        continue\nprint(sum(valid))"
        ],
        ["c4.keys"] =
        [
            "try:\n    print(record[field])\nexcept KeyError:\n    print('MISSING')",
            "record = {}\nfield = ''\ntry:\n    value = record[field]\nexcept KeyError:\n    value = 'MISSING'\nprint(value)"
        ],
        ["c4.packet"] =
        [
            "import json\ndata = json.loads(raw_packet)\nif data['status'] == 200:\n    print(f\"OK {data['node']}: {data['signal']}\")\nelse:\n    print(f\"ERR {data['status']}: {data['node']}\")",
            "import json\nraw_packet = '{}'\npayload = json.loads(raw_packet)\ncode = payload['status']\nnode = payload['node']\nif code == 200:\n    print('OK ' + node + ': ' + payload['signal'])\nelse:\n    print('ERR ' + str(code) + ': ' + node)"
        ],
        ["c4.record"] =
        [
            "class SignalRecord:\n    def __init__(self, channel, timestamp, verified):\n        self.channel = channel\n        self.timestamp = timestamp\n        self.verified = verified\n    def summary(self):\n        tag = 'OK' if self.verified else 'UNVERIFIED'\n        return f'{self.channel}@{self.timestamp} [{tag}]'",
            "class SignalRecord:\n    def __init__(self, channel, timestamp, verified):\n        self.channel = channel\n        self.timestamp = timestamp\n        self.verified = verified\n    def summary(self):\n        if self.verified:\n            return self.channel + '@' + self.timestamp + ' [OK]'\n        return self.channel + '@' + self.timestamp + ' [UNVERIFIED]'"
        ],
        ["c4.request"] =
        [
            "import os\ntoken = os.environ.get('KESTREL_TOKEN', '')\nrequest = {'params': {'channel': channel, 'limit': limit}, 'headers': {'X-Station-Key': token}}\nif not request['headers'].get('X-Station-Key', ''):\n    response = {'status': 401, 'body': 'UNAUTHORIZED'}\nelif channel not in archive:\n    response = {'status': 404, 'body': 'NOT FOUND'}\nelse:\n    response = {'status': 200, 'body': f'{channel} {archive[channel]} (limit {limit})'}\nprint(f\"{response['status']} {response['body']}\")",
            "import os\nchannel = ''\nlimit = 0\narchive = {}\nkey = os.environ.get('KESTREL_TOKEN', '')\nreq = dict(params={'channel': channel, 'limit': limit}, headers={'X-Station-Key': key})\nif key == '':\n    res = {'status': 401, 'body': 'UNAUTHORIZED'}\nelif req['params']['channel'] in archive:\n    res = {'status': 200, 'body': f\"{channel} {archive[channel]} (limit {limit})\"}\nelse:\n    res = {'status': 404, 'body': 'NOT FOUND'}\nprint(res['status'], res['body'])"
        ],
        ["c4.dossier"] =
        [
            "import json\n\nclass DossierEntry:\n    def __init__(self, channel, reading):\n        self.channel = channel\n        self.reading = reading\n    def line(self):\n        return f'{self.channel}:{self.reading}'\n\nentries = []\nskipped = 0\nfor raw in raw_records:\n    try:\n        data = json.loads(raw)\n        entries.append(DossierEntry(data['channel'], int(data['reading'])))\n    except (json.JSONDecodeError, ValueError, KeyError):\n        skipped += 1\nfor entry in entries:\n    print(entry.line())\nprint(f'VALID={len(entries)} SKIPPED={skipped}')",
            "import json\nraw_records = []\n\nclass DossierEntry:\n    def __init__(self, channel, reading):\n        self.channel = channel\n        self.reading = reading\n    def line(self):\n        return str(self.channel) + ':' + str(self.reading)\n\nvalid = 0\nbad = 0\nfor text in raw_records:\n    try:\n        obj = json.loads(text)\n        ch = obj['channel']\n        val = int(obj['reading'])\n    except ValueError:\n        bad += 1\n        continue\n    except KeyError:\n        bad += 1\n        continue\n    print(DossierEntry(ch, val).line())\n    valid += 1\nprint(f'VALID={valid} SKIPPED={bad}')"
        ],
        ["ec2.audit"] =
        [
            "verified = 0\npassengers = 0\nflagged = 0\nstatus = input()\nwhile status != 'SEAL':\n    count = int(input())\n    if status == 'PUNCHED' and count >= 1 and count <= 4:\n        verified += 1\n        passengers += count\n    else:\n        flagged += 1\n    status = input()\nprint(f'VERIFIED={verified} PASSENGERS={passengers} FLAGGED={flagged}')",
            "v = 0\np = 0\nf = 0\nwhile True:\n    tag = input()\n    if tag == 'SEAL':\n        break\n    n = int(input())\n    if tag == 'PUNCHED' and 1 <= n and n <= 4:\n        v = v + 1\n        p = p + n\n    else:\n        f = f + 1\nprint(f'VERIFIED={v} PASSENGERS={p} FLAGGED={f}')"
        ],
        ["ec2.drill"] =
        [
            "count = 0\nline = input()\nwhile line != 'DONE':\n    n = int(line)\n    if n >= 1 and n <= 4:\n        count += 1\n    line = input()\nprint(count)",
            "total = 0\nwhile True:\n    raw = input()\n    if raw == 'DONE':\n        break\n    num = int(raw)\n    if num >= 1 and num <= 4:\n        total = total + 1\nprint(total)"
        ],
        ["ec2.fresh"] =
        [
            "passed = 0\nslips = 0\nheld = 0\nseal = input()\nwhile seal != 'STOP':\n    n = int(input())\n    if seal == 'INTACT' and n >= 2 and n <= 10:\n        passed += 1\n        slips += n\n    else:\n        held += 1\n    seal = input()\nprint(f'PASSED={passed} SLIPS={slips} HELD={held}')",
            "ok = 0\ntotal = 0\nbad = 0\nwhile True:\n    state = input()\n    if state == 'STOP':\n        break\n    qty = int(input())\n    if state == 'INTACT' and qty >= 2 and qty <= 10:\n        ok = ok + 1\n        total = total + qty\n    else:\n        bad = bad + 1\nprint(f'PASSED={ok} SLIPS={total} HELD={bad}')"
        ],
        ["ec3.correlate"] =
        [
            "def correlate_logs(copper_raw, drum_raw):\n    def parse(raw):\n        out = {}\n        for item in raw.split(','):\n            item = item.strip()\n            if item:\n                t, tag = item.split('=', 1)\n                out[t.strip()] = tag.strip()\n        return out\n    copper = parse(copper_raw)\n    drum = parse(drum_raw)\n    shared_keys = set(copper) & set(drum)\n    only_keys = set(copper) - set(drum)\n    return {\n        'shared': [(t, copper[t], drum[t]) for t in sorted(shared_keys)],\n        'copper_only': [(t, copper[t]) for t in sorted(only_keys)]\n    }",
            "def correlate_logs(copper_raw, drum_raw):\n    c_map = {}\n    for piece in copper_raw.split(','):\n        clean = piece.strip()\n        if '=' in clean:\n            k, v = clean.split('=', 1)\n            c_map[k.strip()] = v.strip()\n    d_map = {}\n    for piece in drum_raw.split(','):\n        clean = piece.strip()\n        if '=' in clean:\n            k, v = clean.split('=', 1)\n            d_map[k.strip()] = v.strip()\n    both = sorted(set(c_map.keys()).intersection(d_map.keys()))\n    live = sorted(set(c_map.keys()).difference(d_map.keys()))\n    return {'shared': [(t, c_map[t], d_map[t]) for t in both], 'copper_only': [(t, c_map[t]) for t in live]}"
        ],
        ["ec3.drill"] =
        [
            "def parse_tags(raw):\n    result = {}\n    for part in raw.split(','):\n        part = part.strip()\n        if part:\n            k, v = part.split('=', 1)\n            result[k.strip()] = v.strip()\n    return result",
            "def parse_tags(raw):\n    out = {}\n    pairs = [p.strip().split('=', 1) for p in raw.split(',') if p.strip()]\n    for key, val in pairs:\n        out[key.strip()] = val.strip()\n    return out"
        ],
        ["ec3.fresh"] =
        [
            "def correlate_manifests(dock_raw, boat_raw):\n    def load(raw):\n        data = {}\n        for chunk in raw.split(';'):\n            chunk = chunk.strip()\n            if chunk:\n                slip, tm = chunk.split('=', 1)\n                data[slip.strip()] = tm.strip()\n        return data\n    dock = load(dock_raw)\n    boat = load(boat_raw)\n    both = sorted(set(dock) & set(boat))\n    only = sorted(set(dock) - set(boat))\n    return {'confirmed': [(s, dock[s], boat[s]) for s in both], 'dock_only': [(s, dock[s]) for s in only]}",
            "def correlate_manifests(dock_raw, boat_raw):\n    d = {k.strip(): v.strip() for item in dock_raw.split(';') if item.strip() for k, v in [item.split('=', 1)]}\n    b = {k.strip(): v.strip() for item in boat_raw.split(';') if item.strip() for k, v in [item.split('=', 1)]}\n    shared = sorted(set(d.keys()).intersection(b.keys()))\n    left = sorted(set(d.keys()).difference(b.keys()))\n    return {'confirmed': [(s, d[s], b[s]) for s in shared], 'dock_only': [(s, d[s]) for s in left]}"
        ],
        ["ec4.diagnostic"] =
        [
            "import json\n\nclass CircuitDiagnostic:\n    def __init__(self):\n        self.circuits = {}\n        self.corrupted = 0\n    def ingest(self, raw_lines):\n        for raw in raw_lines:\n            try:\n                data = json.loads(raw)\n                name = data['circuit']\n                volts = int(data['voltage'])\n                patched = data['patched']\n                self.circuits[name] = (volts, patched)\n            except (json.JSONDecodeError, ValueError, KeyError, TypeError):\n                self.corrupted += 1\n    def report(self):\n        out = []\n        for name in sorted(self.circuits):\n            volts, patched = self.circuits[name]\n            status = 'PATCHED' if patched else 'CLEAN'\n            out.append(f'{name}: {volts}V {status}')\n        out.append(f'CIRCUITS={len(self.circuits)} CORRUPTED={self.corrupted}')\n        return '\\n'.join(out)",
            "import json\n\nclass CircuitDiagnostic:\n    def __init__(self):\n        self.records = {}\n        self.bad = 0\n    def ingest(self, raw_lines):\n        for line in raw_lines:\n            try:\n                obj = json.loads(line)\n                c = obj['circuit']\n                v = int(obj['voltage'])\n                p = obj['patched']\n            except ValueError:\n                self.bad += 1\n                continue\n            except KeyError:\n                self.bad += 1\n                continue\n            except TypeError:\n                self.bad += 1\n                continue\n            self.records[c] = (v, p)\n    def report(self):\n        rows = [f\"{k}: {self.records[k][0]}V {'PATCHED' if self.records[k][1] else 'CLEAN'}\" for k in sorted(self.records)]\n        rows.append(f'CIRCUITS={len(self.records)} CORRUPTED={self.bad}')\n        return '\\n'.join(rows)"
        ],
        ["ec4.drill"] =
        [
            "import json\n\nclass LineArchive:\n    def __init__(self):\n        self.valid = []\n        self.skipped = 0\n    def add_json(self, raw):\n        try:\n            data = json.loads(raw)\n            self.valid.append((data['circuit'], int(data['voltage'])))\n        except (json.JSONDecodeError, ValueError, KeyError):\n            self.skipped += 1",
            "import json\n\nclass LineArchive:\n    def __init__(self):\n        self.valid = []\n        self.skipped = 0\n    def add_json(self, raw):\n        try:\n            rec = json.loads(raw)\n            pair = (rec['circuit'], int(rec['voltage']))\n        except ValueError:\n            self.skipped += 1\n            return\n        except KeyError:\n            self.skipped += 1\n            return\n        self.valid.append(pair)"
        ],
        ["ec4.fresh"] =
        [
            "import json\n\nclass RelayAudit:\n    def __init__(self):\n        self.junctions = {}\n        self.rejected = 0\n    def load(self, raw_records):\n        for raw in raw_records:\n            try:\n                data = json.loads(raw)\n                j = data['junction']\n                amps = int(data['amps'])\n                bypass = data['bypass']\n                self.junctions[j] = (amps, bypass)\n            except (json.JSONDecodeError, ValueError, KeyError, TypeError):\n                self.rejected += 1\n    def summary(self):\n        lines = [f\"{j}: {self.junctions[j][0]}A {'BYPASS' if self.junctions[j][1] else 'NORMAL'}\" for j in sorted(self.junctions)]\n        lines.append(f'OK={len(self.junctions)} REJECTED={self.rejected}')\n        return '\\n'.join(lines)",
            "import json\n\nclass RelayAudit:\n    def __init__(self):\n        self.items = {}\n        self.bad = 0\n    def load(self, raw_records):\n        for text in raw_records:\n            try:\n                d = json.loads(text)\n                name = d['junction']\n                val = int(d['amps'])\n                flag = d['bypass']\n            except (ValueError, KeyError, TypeError):\n                self.bad += 1\n                continue\n            self.items[name] = (val, flag)\n    def summary(self):\n        out = []\n        for k in sorted(self.items):\n            a, b = self.items[k]\n            out.append(f\"{k}: {a}A {'BYPASS' if b else 'NORMAL'}\")\n        out.append(f'OK={len(self.items)} REJECTED={self.bad}')\n        return '\\n'.join(out)"
        ]
    };

    /// <summary>Plausible wrong programs expected to yield RequirementNotMet or PythonError for every graded Code beat.</summary>
    internal static readonly IReadOnlyDictionary<string, string[]> NearMisses = new Dictionary<string, string[]>
    {
        ["c2.tally"] =
        [
            "total = input()\ncancelled = input()\nprint(total - cancelled)",
            "total = int(input())\ncancelled = int(input())\nprint(str(total - cancelled))"
        ],
        ["c2.gate"] =
        [
            "print(str((punched >= 1 or verified) and not sealed))",
            "print(punched >= 1 or verified and not sealed)"
        ],
        ["c2.sort"] =
        [
            "stamp = input()\nif stamp == 'PUNCHED':\n    print('BOARDED')\nif stamp == 'ISSUED':\n    print('UNUSED')\nelse:\n    print('UNKNOWN')",
            "stamp = input()\nif stamp == 'PUNCHED' or stamp == 'ISSUED':\n    print('BOARDED')\nelif stamp == 'TORN':\n    print('UNKNOWN')\nelse:\n    print('UNKNOWN')"
        ],
        ["c2.report"] =
        [
            "print('REGISTER ' + register + ': ' + str(boarded) + ' boarded, ' + str(unused) + ' unused')",
            "print(f'REGISTER {register}: {boarded} boarded')"
        ],
        ["c2.poll"] =
        [
            "print(2)",
            "line = input()\ncount = 0\nwhile line != 'END':\n    if line == 'PUNCHED':\n        count += 1\n    line = input()\nprint(count + 1)"
        ],
        ["c3.slips"] =
        [
            "slips.append(extra)\nprint(slips[0])\nprint([slips[-2], slips[-1]])",
            "print(slips[0])\nprint(slips[-2:])"
        ],
        ["c3.filter"] =
        [
            "for entry in tray:\n    print('MATCH', entry)",
            "print('MATCH PUNCHED ferry 62 dock')\nprint('MATCH PUNCHED ferry 62 boat')"
        ],
        ["c3.match"] =
        [
            "def match_slips(dock_slips, boat_slips):\n    count = 0\n    for s in dock_slips:\n        if s in boat_slips:\n            count += 1\n    return count",
            "def match_slips(dock_slips, boat_slips):\n    print(len(set(dock_slips) & set(boat_slips)))"
        ],
        ["c3.tally"] =
        [
            "counts = {}\nfor number, side in stamps:\n    counts[number] = counts.get(number, 0) + 1\nprint(counts.get(target, 0))",
            "counts = {}\nfor entry in stamps:\n    if entry[1] != 'void':\n        counts[entry[0]] = counts.get(entry[0], 0) + 1\nprint(counts.get(target, 0))"
        ],
        ["c3.sets"] =
        [
            "out = []\nfor x in dock_log:\n    if x in boat_log and x not in out:\n        out.append(x)\nprint(sorted(out))",
            "print(sorted(set(dock_log) | set(boat_log)))"
        ],
        ["c3.parse"] =
        [
            "out = []\nfor p in raw_log.split(','):\n    if p.strip():\n        out.append(p.strip())\nprint(out)",
            "print([p.strip() for p in raw_log.split(',')])"
        ],
        ["c4.salvage"] =
        [
            "total = 0\nfor item in lines:\n    try:\n        total += int(item)\n    except:\n        pass\nprint(total)",
            "print(sum(int(item) for item in lines))"
        ],
        ["c4.keys"] =
        [
            "print(record[field])",
            "try:\n    print(record[field])\nexcept Exception:\n    print('MISSING')"
        ],
        ["c4.packet"] =
        [
            "import json\ndata = json.loads(raw_packet)\nprint(f\"OK {data['node']}: {data['signal']}\")",
            "print('OK ridge-hut: LIVE')"
        ],
        ["c4.record"] =
        [
            "class SignalRecord:\n    def __init__(self, channel, timestamp, verified):\n        self.channel = channel\n        self.timestamp = timestamp\n        self.verified = verified\n    def summary(self):\n        return f'{self.channel}@{self.timestamp} [OK]'",
            "class SignalRecord:\n    def __init__(self, channel, timestamp, verified):\n        self.channel = channel\n        self.timestamp = timestamp\n        self.verified = verified"
        ],
        ["c4.request"] =
        [
            "import os\ntoken = os.environ['KESTREL_TOKEN']\nprint(f'200 {channel} {archive[channel]} (limit {limit})')",
            "import os\ntoken = os.environ.get('KESTREL_TOKEN', '')\nprint(f'200 {channel} {archive.get(channel, 0)} (limit {limit})')"
        ],
        ["c4.dossier"] =
        [
            "import json\nclass DossierEntry:\n    def __init__(self, channel, reading):\n        self.channel = channel\n        self.reading = reading\n    def line(self):\n        return f'{self.channel}:{self.reading}'\nentries = []\nskipped = 0\nfor raw in raw_records:\n    try:\n        data = json.loads(raw)\n        entries.append(DossierEntry(data['channel'], int(data['reading'])))\n    except:\n        skipped += 1\nfor e in entries:\n    print(e.line())\nprint(f'VALID={len(entries)} SKIPPED={skipped}')",
            "import json\nfor raw in raw_records:\n    data = json.loads(raw)\n    print(f\"{data['channel']}:{int(data['reading'])}\")"
        ],
        ["ec2.audit"] =
        [
            "verified = 0\npassengers = 0\nflagged = 0\nstatus = input()\nwhile status != 'SEAL':\n    count = int(input())\n    if status == 'PUNCHED':\n        verified += 1\n        passengers += count\n    else:\n        flagged += 1\n    status = input()\nprint(f'VERIFIED={verified} PASSENGERS={passengers} FLAGGED={flagged}')",
            "print('VERIFIED=2 PASSENGERS=3 FLAGGED=2')"
        ],
        ["ec2.drill"] =
        [
            "count = 0\nline = input()\nwhile line != 'DONE':\n    n = int(line)\n    if n > 1 and n < 4:\n        count += 1\n    line = input()\nprint(count)",
            "print(2)"
        ],
        ["ec2.fresh"] =
        [
            "passed = 0\nslips = 0\nheld = 0\nseal = input()\nwhile seal != 'STOP':\n    n = int(input())\n    if seal == 'INTACT':\n        passed += 1\n        slips += n\n    else:\n        held += 1\n    seal = input()\nprint(f'PASSED={passed} SLIPS={slips} HELD={held}')",
            "print('PASSED=2 SLIPS=15 HELD=2')"
        ],
        ["ec3.correlate"] =
        [
            "def correlate_logs(copper_raw, drum_raw):\n    return {'shared': [], 'copper_only': []}",
            "def correlate_logs(copper_raw, drum_raw):\n    c = {p.split('=')[0]: p.split('=')[1] for p in copper_raw.split(',') if p}\n    d = {p.split('=')[0]: p.split('=')[1] for p in drum_raw.split(',') if p}\n    return {'shared': [(t, c[t], d[t]) for t in sorted(set(c) & set(d))], 'copper_only': [(t, c[t]) for t in sorted(set(c) - set(d))]}"
        ],
        ["ec3.drill"] =
        [
            "def parse_tags(raw):\n    return {p.split('=')[0]: p.split('=')[1] for p in raw.split(',') if p}",
            "def parse_tags(raw):\n    return {}"
        ],
        ["ec3.fresh"] =
        [
            "def correlate_manifests(dock_raw, boat_raw):\n    return {'confirmed': [], 'dock_only': []}",
            "def correlate_manifests(dock_raw, boat_raw):\n    d = {p.split('=')[0]: p.split('=')[1] for p in dock_raw.split(';') if p}\n    b = {p.split('=')[0]: p.split('=')[1] for p in boat_raw.split(';') if p}\n    return {'confirmed': [(s, d[s], b[s]) for s in sorted(set(d) & set(b))], 'dock_only': [(s, d[s]) for s in sorted(set(d) - set(b))]}"
        ],
        ["ec4.diagnostic"] =
        [
            "import json\nclass CircuitDiagnostic:\n    def __init__(self):\n        self.circuits = {}\n        self.corrupted = 0\n    def ingest(self, raw_lines):\n        for raw in raw_lines:\n            try:\n                data = json.loads(raw)\n                self.circuits[data['circuit']] = (int(data['voltage']), data['patched'])\n            except:\n                self.corrupted += 1\n    def report(self):\n        lines = [f\"{k}: {v[0]}V {'PATCHED' if v[1] else 'CLEAN'}\" for k, v in sorted(self.circuits.items())]\n        lines.append(f'CIRCUITS={len(self.circuits)} CORRUPTED={self.corrupted}')\n        return '\\n'.join(lines)",
            "import json\nclass CircuitDiagnostic:\n    def __init__(self):\n        self.circuits = {}\n    def ingest(self, raw_lines):\n        for raw in raw_lines:\n            data = json.loads(raw)\n            self.circuits[data['circuit']] = (int(data['voltage']), data['patched'])\n    def report(self):\n        return ''"
        ],
        ["ec4.drill"] =
        [
            "import json\nclass LineArchive:\n    def __init__(self):\n        self.valid = []\n        self.skipped = 0\n    def add_json(self, raw):\n        try:\n            data = json.loads(raw)\n            self.valid.append((data['circuit'], int(data['voltage'])))\n        except Exception:\n            self.skipped += 1",
            "import json\nclass LineArchive:\n    def __init__(self):\n        self.valid = []\n        self.skipped = 0\n    def add_json(self, raw):\n        data = json.loads(raw)\n        self.valid.append((data['circuit'], int(data['voltage'])))"
        ],
        ["ec4.fresh"] =
        [
            "import json\nclass RelayAudit:\n    def __init__(self):\n        self.junctions = {}\n        self.rejected = 0\n    def load(self, raw_records):\n        for raw in raw_records:\n            try:\n                d = json.loads(raw)\n                self.junctions[d['junction']] = (int(d['amps']), d['bypass'])\n            except:\n                self.rejected += 1\n    def summary(self):\n        lines = [f\"{k}: {v[0]}A {'BYPASS' if v[1] else 'NORMAL'}\" for k, v in sorted(self.junctions.items())]\n        lines.append(f'OK={len(self.junctions)} REJECTED={self.rejected}')\n        return '\\n'.join(lines)",
            "import json\nclass RelayAudit:\n    def __init__(self):\n        self.junctions = {}\n    def load(self, raw_records):\n        for raw in raw_records:\n            d = json.loads(raw)\n            self.junctions[d['junction']] = (int(d['amps']), d['bypass'])\n    def summary(self):\n        return ''"
        ]
    };
}
