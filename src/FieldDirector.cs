using System.Text.RegularExpressions;

namespace Kestrel;

internal sealed record DirectorContext(string SceneKey, int TurnVersion, string[] UnlockedEvidence,
    string SourceCode = "", string Output = "", string Error = "", string ChecksSummary = "", string[]? FailedChecks = null,
    string Prediction = "", int HelpTier = 1, int MasteryStreak = 0, bool QuietMode = false, int LessonLevel = 0,
    GradeOutcomeKind OutcomeKind = GradeOutcomeKind.None, string FailureDetail = "", bool IsFirstFailure = false,
    string DifficultyMode = "Guided", string[]? UnlockedSkills = null);

internal sealed record DirectorCard(string Id, string Text);

internal sealed record DirectorReply(string SceneKey, int TurnVersion, string? Text, string? CardId,
    DirectorCard[] Shortlist, FieldSelection Selection, bool UsedFallback = false)
{
    public bool IsCurrent(string sceneKey, int turnVersion) => SceneKey == sceneKey && TurnVersion == turnVersion;
}

internal sealed class FieldDirector
{
    internal const string Missing = "The records you’ve uncovered don’t answer that yet. Inspect the desk items or test a call on the receiver.";

    private sealed record Ladder(string Id, string Question, string Nudge, string Example)
    {
        public DirectorCard At(int tier) =>
            new(Id, tier == 3 ? Example : tier == 2 ? Nudge : Question);
    }

    private static readonly Ladder Contact = new("contact",
        "What words will Python send from inside the quotes? Inspect the brass plate for a clue, then try a hail of your own.",
        "Edit the text inside the quotation marks in print(). Keep the matching quotes and parentheses, then run your new hail.",
        "A print call sends the text between the quotes. Try this on a different channel:\nprint(\"Weather desk, checking in\")");
    private static readonly Ladder Echo = new("echo",
        "The receiver just echoed its buffered call. Inspect the brass plate and look at the words inside the quotes. What could you send instead?",
        "The output still matches the buffered hail. Change the string inside print() so the receiver sends your own words.",
        "Change the message inside the quotes. On a weather channel, print(\"Wind gauge online\") sends a different message from print(\"Wind gauge idle\").");
    private static readonly Ladder Date = new("date",
        "What two pieces of information need to reach the station? How many nonblank lines did Python send?",
        "Use two separate output lines. Identify yourself on one and ask for the date at the station on the other. Compare the actual lines with the tests.",
        "Two print calls normally send two lines. On a weather channel:\nprint(\"Wind from the west\")\nprint(\"Pressure is falling\")");
    private static readonly Ladder Identity = new("identity",
        "Look at the two lines that went out. Which one tells the station who called?",
        "Keep the date question and use the other line to report your name, role, or call sign.",
        "A weather monitor could label its readings on separate lines:\nprint(\"North lookout reporting\")\nprint(\"Cloud base is dropping\")");
    private static readonly Ladder DateRequest = new("date-request",
        "Which line asks about the calendar the station is using right now?",
        "Keep your identification on one line. Use the other to ask for the day, month, or year the station is recording now.",
        "A question can be printed as text with matching quotes:\nprint(\"How strong is the wind?\")");
    private static readonly Ladder Gap = new("discrepancy",
        "Which of the two years is later? What would tell you how far apart they are?",
        "Subtract the earlier year from the later year. Enter the result in the gap check or print the difference in Python. You can also skip to the signals.",
        "To work out the gap between two weather surveys, subtract the earlier year:\nprint(2024 - 2017)");
    private static readonly Ladder Operator = new("operator",
        "What does Iris have time to tell you? Compare what the final print sends with the one request you want her to hear.",
        "Use the operator circuit to ask for a single reading about her location or a voice on the line. Check which stored request the final print reads.",
        "To send the newer note on a weather channel:\nold_note = \"Check battery\"\nnew_note = \"Check antenna\"\nprint(new_note)");
    private static readonly Ladder Archive = new("archive",
        "Which single page would you like from the drum? Does the request in your output name that page?",
        "Ask for one archive reading about maintenance or the final sign-off. Compare the printed request with the values assigned above it.",
        "To read a newer weather card:\nfirst_card = \"Rainfall summary\"\nsecond_card = \"Pressure chart\"\nprint(second_card)");
    private static readonly Ladder Stale = new("stale",
        "Which name does the final print read? Trace it back to the line that assigned its value.",
        "Changing a stored request only affects the output if print() reads that name. Look at the name inside the final parentheses.",
        "A print call reads the value of the name inside its parentheses:\nold_note = \"Check battery\"\nnew_note = \"Check antenna\"\nprint(new_note)");
    private static readonly Ladder Syntax = new("syntax",
        "Look at the line number in the error message (or open the traceback). Count the opening and closing quotes and parentheses on that line.",
        "Check the line Python flagged. Match each opening quote and parenthesis with its closing partner.",
        "This weather message has matching quotes and parentheses:\nprint(\"Fog rolling in\")");
    private static readonly Ladder Name = new("name",
        "Which name did Python fail to find? Is it assigned earlier, spelled the same way, and meant to be read without quotes?",
        "Match the missing name in the traceback to an assignment above it. If the words are meant as literal text, enclose them in quotes.",
        "Assign a value before reading its name:\nvisibility = \"Clear\"\nprint(visibility)");
    private static readonly Ladder Comment = new("comment",
        "The output is empty. Which lines start with #, and does Python execute those lines?",
        "Python ignores comments that start with #. Add an executable print call below the comment and run it.",
        "The first line is a note. The second sends a weather report:\n# Log a reading\nprint(\"Gusts at the ridge\")");
    private static readonly Ladder Error = new("error",
        "Which line does the traceback flag? What value reaches that line just before Python stops?",
        "Open the traceback, find the last reported error, and inspect the line it names before you run again.",
        "Trace the value on a separate line to inspect it:\npulse_count = 6\nprint(pulse_count)");
    private static readonly Ladder Signals = new("signals",
        "Which lead do you want to follow, the voice or the page?",
        "Talking to the operator keeps the voice on the line while the archive page rolls past. Retrieving the archive saves the page while the operator’s call drops. Either opens a lead.",
        "In a weather log, a live call can answer a new question. A paper chart preserves a reading for later.");
    private static readonly Ladder Decision = new("decision",
        "Who will hear the reading if you keep the channel open? What is lost if you ground it?",
        "Holding the line lets dispatch hear both voices. Grounding the line silences the valley speaker and leaves Iris off the dispatch log. Choose which consequence you can accept.",
        "A nearby weather desk could relay a disputed report with both accounts, or silence the relay and keep the exchange private.");
    private static readonly Ladder ArchiveDecision = new("archive-decision",
        "Who could challenge the record if you published it? Whose privacy would change?",
        "Publishing lets former crew challenge the packet and exposes three home addresses. Sealing protects those addresses and limits access to the custodian.",
        "A weather club might open its notebooks for public review or let only its keeper see the volunteers’ addresses.");
    private static readonly Ladder Checkpoint = new("checkpoint",
        "Which lead appears on your incident slip?",
        "The receiver decision is recorded. Enter the records room to follow the lead on the slip.",
        "A weather desk might carry a discrepancy from a radio report into the gauge ledger for comparison.");
    private static readonly Ladder Register = new("register",
        "If the register number changes, which value should your print call read?",
        "Store the result of input() and print that value on one line. Try the register in Desk Evidence, then check whether the same code follows changed input.",
        "On a weather desk:\nstation_code = input()\nprint(station_code)\nTry typing WIND-4, then MIST-9.");
    private static readonly Ladder Checker = new("checker",
        "Which part of the first condition lets an issued fare take the same branch as a punched pass?",
        "Trace ISSUED bus fare through the or condition. Keep PUNCHED as boarding evidence, ISSUED for the unused branch, and UNMATCHED for the unknown branch.",
        "At a library, a RESERVED book and a COLLECTED book are different. Test the prefix of COLLECTED atlas and RESERVED map against separate branches.");
    private static readonly Ladder Attribution = new("attribution",
        "Whose words and whose count would each report preserve?",
        "Iris can revise her own sentence in a private draft without public certification. Ada can certify the count for the public file without Iris’s name.",
        "A witness can approve a private statement. A clerk can instead certify an anonymized total for public review.");
    private static readonly Ladder CaseClosed = new("case-closed",
        "What does the case slip carry into the next investigation?",
        "Your attribution is filed and the checker is saved. Open Case 03 to investigate the shutdown.",
        "A report can carry a verified count forward while keeping its underlying testimony private.");
    private static readonly Ladder Loop = new("loop",
        "Which lines run once for each record? Does the print include the original row?",
        "Indent print inside the for loop. Print BOARDED alongside the whole current record so a changed transfer number and stamp stay visible.",
        "A weather log can preserve each original reading:\nfor reading in [\"north 18\", \"east 23\"]:\n    print(\"LOGGED\", reading)");
    private static readonly Ladder PairingHandoff = new("pairing-handoff",
        "What information survived in both printed trays?",
        "Your loop kept each transfer number and stamp. Continue to pairing to compare the two halves.",
        "Keep both the gauge identifier and the reading when carrying rows into another tool.");
    private static readonly Ladder Function = new("function",
        "When should a dock number count? What stops a repeated dock slip counting twice?",
        "In confirmed_count, check that the same transfer appears in boat before counting it. Also check whether that transfer has already been counted. A dock-only or mismatched stub counts zero.",
        "A library counts matched desk and shelf scans once. If desk has A7, A7, B9 and shelf has A7, C2, only A7 counts.");
    private static readonly Ladder Reading = new("reading",
        "Which observation shows a response to something written tonight? Which compares both strips?",
        "Replay both strips and ask the copper line a fresh question. Pin the observation that bears on each voice: a new reply or matching timings. File the transfer and count from your tool.",
        "If a time signal repeats the same cough at the same offset, compare the two recordings. A reply to a newly typed phrase tests the separate live channel.");
    private static readonly Ladder Disposition = new("disposition",
        "What happens to the broadcast and the separate emergency phone under each decision?",
        "Keeping it on air disconnects the all-clear feed and tests a fresh dispatch reading. Decommissioning archives the broadcast, tests the copper phone, then pulls the exhibit fuse.",
        "A museum can keep a display working with the faulty recording disconnected, or archive the display while retaining its separate emergency phone.");
    private static readonly Ladder Practice = new("practice",
        "How does your saved checker handle an unchecked slip and a record you typed yourself?",
        "Run the earned checker on all three unchecked slips. Type a custom record to check the same rules against changed input.",
        "Try a library classifier on READY blue atlas, WAITING red map, and an unfamiliar stamp.");
    private static readonly Ladder Finale = new("finale",
        "What will change when the player types a different clue or chooses the other decision?",
        "Set both test clue fields to values your inspect function handles. Give each clue its own printed finding and each decision its own ending, then run all four tests.",
        "In a greenhouse mystery, inspect(\"dry\") could return \"A cracked tray\" and inspect(\"wet\") could return \"A leaking pipe\". Venting the room and calling the keeper can each print a different ending.");
    private static readonly Ladder Findings = new("findings",
        "Which branch of inspect handles each test clue? What does each return?",
        "Trace the two test values through inspect(clue). Make each return distinct text, then print the returned finding.",
        "Compare clue == \"frost\" with clue == \"mist\" and return a different greenhouse observation for each.");
    private static readonly Ladder Endings = new("endings",
        "What does the script print for decision 1? What changes for decision 2?",
        "Follow the decision branch for each input. Give each branch its own ending text and check what Python prints.",
        "If choice is \"1\", print a caretaker locking the greenhouse. For \"2\", print a gardener opening the vents.");
    private static readonly Ladder Complete = new("complete",
        "Which path would you like to play through first?",
        "Use Play it to walk through either path. Save My mystery as a .py file to run it in ordinary Python.",
        "Run a saved greenhouse story twice, choosing a different decision on the second run.");

    // Cases 02–04 lab & extra-credit authored ladders (domain-neutral analogous examples in Tier 3).
    private static readonly Ladder C2Tally = new("c2.tally",
        "What type does input() return before conversion? What happens if you subtract two strings?",
        "Convert both input() lines with int(), subtract the second integer from the first, and print the integer directly (without wrapping it in str()).",
        "On a weather ledger:\nlogged = int(input())\nvoided = int(input())\nprint(logged - voided)");
    private static readonly Ladder C2Compare = new("c2.compare",
        "Do \"12\" and 12 have the same Python type when == compares them?",
        "Compare the string \"12\" (str) against the integer 12 (int). Python checks type compatibility without converting text into numbers during ==.",
        "In a weather console, \"8\" == 8 evaluates to False, while int(\"8\") == 8 evaluates to True.");
    private static readonly Ladder C2Gate = new("c2.gate",
        "Which two conditions should be grouped with parentheses before combining with and not?",
        "Group (punched >= 1 or verified) inside parentheses, combine with and not sealed, and print the Boolean value itself.",
        "On a storm shutter:\nready = (gusts >= 20 or manual_latch) and not locked\nprint(ready)");
    private static readonly Ladder C2Sort = new("c2.sort",
        "How do you make Python pick exactly one of three verdicts from top to bottom?",
        "Read one line with input() and use if for \"PUNCHED\", elif for \"ISSUED\", and else for anything else.",
        "On a library desk:\nmark = input()\nif mark == \"RETURNED\":\n    print(\"SHELVED\")\nelif mark == \"HELD\":\n    print(\"WAITING\")\nelse:\n    print(\"CHECK\")");
    private static readonly Ladder C2Report = new("c2.report",
        "How does an f-string insert variable values directly into a single template line?",
        "Prefix the string with f and place {register}, {boarded}, and {unused} inside the exact template text.",
        "On a gauge printout:\nprint(f\"GAUGE {code}: {ok} steady, {warn} alerts\")");
    private static readonly Ladder C2Poll = new("c2.poll",
        "Which line updates the loop variable before the next iteration, and what stops the loop?",
        "Use a while loop that keeps reading input() until \"END\" arrives, incrementing a counter whenever a line equals \"PUNCHED\", then print the counter after the loop.",
        "Polling weather beacons until \"STOP\":\ncount = 0\nping = input()\nwhile ping != \"STOP\":\n    if ping == \"CLEAR\":\n        count += 1\n    ping = input()\nprint(count)");
    private static readonly Ladder C2Recap = new("c2.recap",
        "Which Case 02 skill connects directly to the records-room checker?",
        "Your lab skills are ready. Return to the desk to inspect the dispatch register and repair the ticket checker.",
        "Carry int(), comparisons, if/elif/else, f-strings, and while loops forward to the next station desk.");

    private static readonly Ladder C3Slips = new("c3.slips",
        "How do you add one item to the end of a list, read its first item, and slice its last two items?",
        "Call slips.append(extra), print slips[0] using indexing, and print slips[-2:] using a slice.",
        "On a weather tray:\nbatches.append(new_id)\nprint(batches[0])\nprint(batches[-2:])");
    private static readonly Ladder C3Filter = new("c3.filter",
        "How do you test each entry inside a for loop while keeping its full text intact?",
        "Loop over tray with for, check entry.startswith(\"PUNCHED\"), and print \"MATCH\" followed by the full entry.",
        "Filtering storm alerts:\nfor note in notes:\n    if note.startswith(\"GALE\"):\n        print(\"ALERT\", note)");
    private static readonly Ladder C3Match = new("c3.match",
        "How do you count each shared slip once without double-counting duplicates, and send that number back to the caller?",
        "Define def match_slips(dock_slips, boat_slips): and return the integer count of unique slips appearing in both lists.",
        "Counting shared library barcodes:\ndef shared_books(desk, shelf):\n    seen = []\n    for code in desk:\n        if code in shelf and code not in seen:\n            seen.append(code)\n    return len(seen)");
    private static readonly Ladder C3Scope = new("c3.scope",
        "What does a function hand back if it calls print() instead of return, and where does a local variable live?",
        "Without return, a function returns None even if it prints a number. Variables created inside a function stay local and raise NameError outside.",
        "If def measure(): x = 5; print(x) runs, result = measure() stores None and x does not exist outside measure.");
    private static readonly Ladder C3Tally = new("c3.tally",
        "How can a for loop unpack both parts of each (number, side) tuple and count valid entries in a dictionary?",
        "Unpack for number, side in stamps:, skip entries where side == \"void\", increment a dictionary count per number, and print counts.get(target, 0).",
        "Counting sensor pings:\ntally = {}\nfor sensor, state in pings:\n    if state != \"off\":\n        tally[sensor] = tally.get(sensor, 0) + 1\nprint(tally.get(query, 0))");
    private static readonly Ladder C3Sets = new("c3.sets",
        "Which set operation keeps only items present in both logs, and how do you print a set in deterministic order?",
        "Convert dock_log and boat_log with set(), intersect them with & or .intersection(), and print sorted(...) of the result.",
        "Overlapping storm gauges:\ncommon = set(north_ids) & set(south_ids)\nprint(sorted(common))");
    private static readonly Ladder C3Parse = new("c3.parse",
        "How can .split(), .strip(), and a list comprehension clean spaces and drop blank pieces in one pass?",
        "Split raw_log on \",\", strip each piece with .strip(), and filter out empty strings inside a list comprehension, then print the list.",
        "Cleaning weather timestamps:\ntimes = [part.strip() for part in raw_line.split(\",\") if part.strip()]\nprint(times)");
    private static readonly Ladder C3Recap = new("c3.recap",
        "How do lists, loops, functions, dicts, and sets prepare you for the shutdown investigation?",
        "Your Case 03 lab is complete. Return to the desk to inspect the ferry trays and pair the boarding slips.",
        "Use loops to preserve full rows and functions with return to test fresh trays reliably.");

    private static readonly Ladder C4Salvage = new("c4.salvage",
        "Which specific exception does int() raise on damaged text, and why should you wrap only the risky conversion?",
        "Loop over lines, put int(item) inside try:, catch except ValueError: to skip bad text (never bare except:), and print the total.",
        "Summing noisy gauge readings:\ntotal = 0\nfor raw in samples:\n    try:\n        total += int(raw)\n    except ValueError:\n        continue\nprint(total)");
    private static readonly Ladder C4Keys = new("c4.keys",
        "Which exception does record[field] raise when field is missing?",
        "Put print(record[field]) inside try: and handle except KeyError: by printing \"MISSING\" (avoid bare except: or except Exception:).",
        "Reading an optional weather header:\ntry:\n    print(header[key])\nexcept KeyError:\n    print(\"MISSING\")");
    private static readonly Ladder C4Catch = new("c4.catch",
        "What happens to a misspelled variable name inside a try block when the handler is a bare except:?",
        "A bare except: catches NameError along with data errors, hiding the typo behind a fake fallback value instead of alerting you.",
        "Catching only ValueError lets a misspelled variable raise NameError immediately so you spot the bug.");
    private static readonly Ladder C4Packet = new("c4.packet",
        "Which standard-library function turns a JSON string into a Python dictionary?",
        "Import json, decode raw_packet with json.loads(raw_packet), check whether data[\"status\"] == 200, and print the matching OK or ERR line.",
        "Decoding a weather packet:\nimport json\npkg = json.loads(raw)\nif pkg[\"status\"] == 200:\n    print(f\"OK {pkg['site']}: {pkg['state']}\")\nelse:\n    print(f\"ERR {pkg['status']}: {pkg['site']}\")");
    private static readonly Ladder C4Record = new("c4.record",
        "How does __init__ store attributes on self so a method like summary(self) can read them later?",
        "Define class SignalRecord with __init__(self, channel, timestamp, verified) storing self.channel, self.timestamp, and self.verified, and return the formatted string from summary(self).",
        "A weather sample class:\nclass WindSample:\n    def __init__(self, site, knots, ok):\n        self.site = site\n        self.knots = knots\n        self.ok = ok\n    def label(self):\n        tag = \"OK\" if self.ok else \"CHECK\"\n        return f\"{self.site}@{self.knots} [{tag}]\"");
    private static readonly Ladder C4Request = new("c4.request",
        "How do you read KESTREL_TOKEN safely when it might be absent, and how do params/headers map to 200, 401, and 404?",
        "Import os, read os.environ.get(\"KESTREL_TOKEN\", \"\"), build request (params/headers) and response (status/body) dicts, and print status and body.",
        "Offline sensor query:\nimport os\nkey = os.environ.get(\"SENSOR_KEY\", \"\")\nreq = {\"params\": {\"site\": site}, \"headers\": {\"X-Key\": key}}\nres = {\"status\": 401, \"body\": \"UNAUTHORIZED\"} if not key else {\"status\": 200, \"body\": site}\nprint(res[\"status\"], res[\"body\"])");
    private static readonly Ladder C4Dossier = new("c4.dossier",
        "How can you parse each JSON line into a DossierEntry while skipping malformed JSON, missing keys, and bad integers safely?",
        "Import json, define DossierEntry with __init__ and line(), loop over raw_records with try / except (json.JSONDecodeError, ValueError, KeyError):, print each valid line(), then VALID=<n> SKIPPED=<m>.",
        "Parsing weather JSON entries into a class:\nimport json\nclass Sample:\n    def __init__(self, site, mm):\n        self.site = site\n        self.mm = mm\n    def text(self):\n        return f\"{self.site}:{self.mm}\"");
    private static readonly Ladder C4Recap = new("c4.recap",
        "How do exceptions, modules, and classes help when writing standalone Python scripts?",
        "Your Case 04 lab is complete. Return to the desk to test your checker and build your standalone mystery.",
        "Combine safe parsing, clean functions or classes, and clear output in any Python script outside the station.");

    private static readonly Ladder Ec2Audit = new("ec2.audit",
        "Which line acts as the sentinel before reading the count line, and which three checks qualify a slip as verified?",
        "Loop while status != \"SEAL\": read count = int(input()), verify status == \"PUNCHED\" and count >= 1 and count <= 4, track verified/passengers/flagged, and print the formatted summary.",
        "Auditing paired gauge lines until \"END\":\nline = input()\nwhile line != \"END\":\n    val = int(input())\n    line = input()");
    private static readonly Ladder Ec2Drill = new("ec2.drill",
        "What stops the while loop, and what range check includes both 1 and 4?",
        "Read lines until \"DONE\", convert each with int(), count values where n >= 1 and n <= 4, and print the count.",
        "Counting readings from 10 to 20 until \"QUIT\":\nline = input()\nwhile line != \"QUIT\":\n    v = int(line)\n    if v >= 10 and v <= 20:\n        hits += 1\n    line = input()");
    private static readonly Ladder Ec2Fresh = new("ec2.fresh",
        "What sentinel ends the carton batch, and which seal and slip range pass audit?",
        "Loop while seal != \"STOP\": read slips = int(input()), pass when seal == \"INTACT\" and slips >= 2 and slips <= 10, track passed/slips/held, and print PASSED=<p> SLIPS=<s> HELD=<h>.",
        "Check the sentinel before reading the second line of each pair so the loop never calls input() past \"STOP\".");
    private static readonly Ladder Ec3Correlate = new("ec3.correlate",
        "How can one helper parse both logs into dicts before sets find shared and copper-only timestamps?",
        "Split each string on \",\", strip blanks, split each entry on \"=\" into dicts, use set intersection and set difference, and return sorted tuple lists under \"shared\" and \"copper_only\".",
        "Correlating two weather logs:\nboth = sorted(set(log_a) & set(log_b))\nonly_a = sorted(set(log_a) - set(log_b))");
    private static readonly Ladder Ec3Drill = new("ec3.drill",
        "How do you skip empty comma-separated fragments and clean spaces on both sides of \"=\"?",
        "Split raw on \",\", strip each part, skip empty strings, split on \"=\" into key and value, strip both, and store in a dict.",
        "Parsing \"SITE=STATE\" pairs:\nfor part in text.split(\",\"):\n    part = part.strip()\n    if part:\n        k, v = part.split(\"=\", 1)\n        table[k.strip()] = v.strip()");
    private static readonly Ladder Ec3Fresh = new("ec3.fresh",
        "Which delimiter separates manifest entries here, and what two keys must the returned dict contain?",
        "Split each manifest on \";\", strip blanks, split each entry on \"=\" into dicts, use sets for overlap and dock-only slips, and return \"confirmed\" and \"dock_only\" sorted tuple lists.",
        "Parse semicolon-separated pairs into two dicts, then compute sorted(set(a) & set(b)) and sorted(set(a) - set(b)).");
    private static readonly Ladder Ec4Diagnostic = new("ec4.diagnostic",
        "Which three fields must each JSON line supply, and which specific exceptions catch malformed or incomplete lines?",
        "In CircuitDiagnostic.ingest, loop over raw_lines using json.loads(), int(data[\"voltage\"]), and data[\"patched\"] inside try / except (json.JSONDecodeError, ValueError, KeyError, TypeError):. In report(), sort circuit names and append the totals line.",
        "Store parsed records in a dict keyed by name inside self, count skipped rows on self, and join sorted formatted lines in the report method.");
    private static readonly Ladder Ec4Drill = new("ec4.drill",
        "Which attributes should LineArchive.__init__ create, and what should add_json do on invalid JSON or missing keys?",
        "Initialize self.valid = [] and self.skipped = 0 in __init__, then decode raw in add_json inside try / except (json.JSONDecodeError, ValueError, KeyError):.",
        "Inside a method, update self.valid.append((name, val)) on success and self.skipped += 1 in the specific except handler.");
    private static readonly Ladder Ec4Fresh = new("ec4.fresh",
        "What schema fields does RelayAudit.load read, and what format does summary() return?",
        "Parse \"junction\", int(\"amps\"), and \"bypass\" inside specific excepts (no bare except:), store valid entries on self, and return sorted \"<junction>: <amps>A BYPASS/NORMAL\" lines plus \"OK=<n> REJECTED=<m>\".",
        "Use a helper dict on self to keep valid junctions, increment self.rejected on specific parse/key/value errors, and join sorted lines in summary().");

    // Targeted runtime error ladders for Case 02–04 beats.
    private static readonly Ladder ValueErr = new("value-error",
        "Which line tried to convert text that isn't a whole number?",
        "ValueError means an operation like int() received text it cannot parse as a number. Check the input value or catch ValueError specifically.",
        "Wrapping a risky conversion:\ntry:\n    n = int(raw)\nexcept ValueError:\n    n = 0");
    private static readonly Ladder KeyErr = new("key-error",
        "Which dictionary key was looked up when it wasn't present?",
        "KeyError means that key does not exist in the dictionary. Use try / except KeyError or dict.get(key, default).",
        "Safe dictionary lookup:\nstatus = info.get(\"state\", \"MISSING\")");
    private static readonly Ladder TypeErr = new("type-error",
        "What types are the two values on the line Python flagged?",
        "TypeError happens when an operation mixes incompatible types—such as subtracting strings or adding str and int. Convert with int() or format with an f-string.",
        "Convert strings before math:\nprint(int(\"9\") - int(\"4\"))");
    private static readonly Ladder EofErr = new("eof-error",
        "Did your loop ask for another input() after the sentinel already arrived?",
        "EOFError means your script called input() more times than lines were supplied. Check your loop sentinel condition before reading again.",
        "Stop reading as soon as the sentinel matches:\nline = input()\nwhile line != \"STOP\":\n    line = input()");

    private readonly Func<string[], string, CancellationToken, Task<FieldSelection>> select;

    public FieldDirector() : this(FieldReference.SelectAsync) { }

    internal FieldDirector(Func<string[], string, CancellationToken, Task<FieldSelection>> select) => this.select = select;

    private static Ladder TaskCard(string scene) => scene switch
    {
        "radio.date" => Date,
        "radio.discrepancy" => Gap,
        "radio.choice" => Signals,
        "radio.continue" => new("continue", "What did the green lamp just confirm?", "Contact is established. Press Continue when you’re ready to date the transmission.", "A weather desk first checks that a channel answers, then asks when a reading was made."),
        "radio.route.operator" => Operator,
        "radio.route.archive" => Archive,
        "radio.decision" => Decision,
        "radio.decision.archive" => ArchiveDecision,
        "radio.checkpoint" => Checkpoint,
        "season.register" => Register,
        "season.checker" => Checker,
        "season.attribution" => Attribution,
        "season.case-closed" => CaseClosed,
        "season.loop" => Loop,
        "season.pairing-handoff" => PairingHandoff,
        "season.function" => Function,
        "season.reading" => Reading,
        "season.disposition" => Disposition,
        "season.practice" => Practice,
        "season.finale" => Finale,
        "season.complete" => Complete,
        "c2.tally" => C2Tally,
        "c2.compare" => C2Compare,
        "c2.gate" => C2Gate,
        "c2.sort" => C2Sort,
        "c2.report" => C2Report,
        "c2.poll" => C2Poll,
        "c2.recap" => C2Recap,
        "c3.slips" => C3Slips,
        "c3.filter" => C3Filter,
        "c3.match" => C3Match,
        "c3.scope" => C3Scope,
        "c3.tally" => C3Tally,
        "c3.sets" => C3Sets,
        "c3.parse" => C3Parse,
        "c3.recap" => C3Recap,
        "c4.salvage" => C4Salvage,
        "c4.keys" => C4Keys,
        "c4.catch" => C4Catch,
        "c4.packet" => C4Packet,
        "c4.record" => C4Record,
        "c4.request" => C4Request,
        "c4.dossier" => C4Dossier,
        "c4.recap" => C4Recap,
        "ec2.audit" => Ec2Audit,
        "ec2.drill" => Ec2Drill,
        "ec2.fresh" => Ec2Fresh,
        "ec3.correlate" => Ec3Correlate,
        "ec3.drill" => Ec3Drill,
        "ec3.fresh" => Ec3Fresh,
        "ec4.diagnostic" => Ec4Diagnostic,
        "ec4.drill" => Ec4Drill,
        "ec4.fresh" => Ec4Fresh,
        _ when scene.StartsWith("relay.", StringComparison.Ordinal) => new("relay", "What changes when the input flips?", "Use the Boolean value supplied by the station. Check the result for both input states.", "If storm_watch is True, not storm_watch evaluates to False. The stored storm_watch value stays True."),
        _ => Contact
    };

    private static bool IsCaseLabScene(string scene) =>
        scene.StartsWith("c2.", StringComparison.Ordinal) || scene.StartsWith("c3.", StringComparison.Ordinal) ||
        scene.StartsWith("c4.", StringComparison.Ordinal) || scene.StartsWith("ec2.", StringComparison.Ordinal) ||
        scene.StartsWith("ec3.", StringComparison.Ordinal) || scene.StartsWith("ec4.", StringComparison.Ordinal);

    private static Ladder Observe(DirectorContext c)
    {
        bool Contains(string text, string fragment) => text.Contains(fragment, StringComparison.OrdinalIgnoreCase);
        bool Failed(string key) => c.FailedChecks?.Contains(key) == true;
        if (c.SceneKey == "season.loop" && (Contains(c.Error, "IndentationError") || Contains(c.Error, "TabError"))) return Loop;
        if (c.SceneKey == "season.finale" && Failed("findings")) return Findings;
        if (c.SceneKey == "season.finale" && Failed("endings")) return Endings;
        if (Regex.IsMatch(c.Error, @"(?m)^NameError: name '(false|true)' is not defined"))
        {
            string hint = RadioDesk.ExplainPythonError(c.Error);
            return new("boolean-case", hint, hint, hint);
        }
        if (Contains(c.Error, "NameError")) return Name;
        if (Contains(c.Error, "SyntaxError") || Contains(c.Error, "IndentationError") || Contains(c.Error, "TabError")) return Syntax;
        if (IsCaseLabScene(c.SceneKey) && c.Error.Length != 0)
        {
            if (Contains(c.Error, "KeyError")) return KeyErr;
            if (Contains(c.Error, "ValueError") || Contains(c.Error, "JSONDecodeError")) return ValueErr;
            if (Contains(c.Error, "TypeError")) return TypeErr;
            if (Contains(c.Error, "EOFError")) return EofErr;
        }
        if (c.Error.Length != 0) return Error;
        if (string.IsNullOrWhiteSpace(c.Output) && c.SourceCode.Split('\n').Any(line => line.TrimStart().StartsWith('#')) &&
            (Failed("words") || Failed("lines") || Failed("new"))) return Comment;
        return c.SceneKey switch
        {
            "radio.contact" when Failed("hail") && !Failed("words") => Echo,
            "radio.date" when !Failed("lines") && Failed("identity") => Identity,
            "radio.date" when !Failed("lines") && Failed("date") => DateRequest,
            "radio.route.operator" or "radio.route.archive" when Failed("new") && Contains(c.Output, "date") => Stale,
            _ => TaskCard(c.SceneKey)
        };
    }

    internal static string ImmediateFirstFailHint(DirectorContext c) =>
        c.FailureDetail.Length > 0 ? c.FailureDetail : c.OutcomeKind == GradeOutcomeKind.PythonError
        ? RadioDesk.ExplainPythonError(c.Error) : Observe(c).Nudge;

    internal static DirectorCard FixedHint(DirectorContext context) => TaskCard(context.SceneKey).At(context.HelpTier);

    internal Task<DirectorReply> CoachAsync(DirectorContext c, CancellationToken token, bool unsolicited = false)
    {
        if (c.IsFirstFailure && c.OutcomeKind is GradeOutcomeKind.PythonError or GradeOutcomeKind.RequirementNotMet)
        {
            var card = new DirectorCard("first-failure", ImmediateFirstFailHint(c));
            return ChooseAsync(c, [card], card.Text, card, token);
        }
        if (token.IsCancellationRequested || unsolicited && (!c.IsFirstFailure && c.DifficultyMode == "Medium" || c.QuietMode || c.MasteryStreak >= 2))
            return Task.FromResult(new DirectorReply(c.SceneKey, c.TurnVersion, null, null, [],
                new FieldSelection(0, null, "", 0, false, false, token.IsCancellationRequested, null)));
        var observed = Observe(c);
        var task = TaskCard(c.SceneKey);
        DirectorCard[] cards = observed == task || c.HelpTier == 3 || c.Error.Length > 0
            ? [observed.At(c.HelpTier)] : [observed.At(c.HelpTier), task.At(c.HelpTier)];
        string Limit(string value, int max) => value.Length <= max ? value : value[..max];
        string query = observed.Id switch
        {
            "echo" => "I ran the buffered hail unchanged and only got an echo. What should I notice?",
            "stale" => "My two variables are assigned but the receiver is repeating the earlier date question. Which name is being read?",
            "syntax" => "Python stopped with a SyntaxError. How do I check the matching quotation marks and parentheses?",
            "name" => "Python reported NameError. Why did it stop?",
            "comment" => "My starter is a comment with # and sends nothing. What should I notice?",
            "date" => "How do I send two separate lines, one for identification and one for the current date?",
            "identity" => "My date question is there but the station still needs my identification. What should I notice?",
            "date-request" => "My identification is there but the station needs a question about its current date. What should I notice?",
            "discrepancy" => "How can I find how many years separate the two records?",
            _ => observed.Nudge
        };
        query += $"\nScene: {c.SceneKey}\nChecks: {c.ChecksSummary}\nPrediction: {Limit(c.Prediction, 180)}" +
            $"\nOutput: {Limit(c.Output, 320)}\nDiagnostic: {Limit(c.Error, 480)}\nSource: {Limit(c.SourceCode, 420)}";
        return ChooseAsync(c, cards, query, cards[0], token);
    }

    private static bool IsOrdinaryGuidance(string question)
    {
        bool Is(string pattern) => Regex.IsMatch(question, pattern, RegexOptions.IgnoreCase);
        return Is(@"^\s*(?:(?:i['’]m|i am|i)\s+)?(?:not sure(?: what to change)?|what to change|not working|don[’']t know)\s*[?!.]*\s*$")
            || Is(@"^\s*(?:(?:i['’]m|i am) stuck[,.! ]*)?(?:what(?:['’]s| is)? next|what (?:should|do|can) i (?:do|try|change)(?: next| now)?|what does the station want|which (?:choice|option) (?:is (?:the )?right(?: one)?|should i (?:pick|choose))|i don['’]t understand what this decision is asking me|how (?:should|do|can) i compare (?:the|this) evidence)\s*[?!.]*\s*$")
            || Is(@"^\s*(?:i['’]m|i am) stuck[.! ]*$");
    }

    private static string? MatchRubberBand(string question)
    {
        if (IsOrdinaryGuidance(question)) return null;
        bool Is(string pattern) => Regex.IsMatch(question, pattern, RegexOptions.IgnoreCase);

        bool pythonNot = Is(@"`not`|\bnot\s+(?:True|False|[a-z]+_[a-z0-9_]+)\b|\bnegat(?:e|ion)\b|\bflip(?:ping)?\b.*\bbool");
        if (pythonNot && Is(@"\b(mutate|change|overwrite|reassign|store|modify)\b"))
            return "Good connection. With storm_watch = True, not storm_watch computes False. The name storm_watch still holds True until you assign another value.";
        if ((pythonNot || Is(@"\b(true|false)\b")) && Is(@"\b(not|false|true)\b.*\b(variables?|names?|assign|directly|itself)\b|\b(need|require|assign|declare)\b.*\bvariables?\b.*\b(not|false|true)\b"))
            return "Yes, you can use the built-in Booleans directly. print(not True) works, as does print(not (5 > 3)). A variable like wind_clear = True lets you reuse a reading.";
        if (Is(@"\b(if|conditions?|truthiness)\b.*\b(variables?|booleans?|false|strings?)\b|\b(variables?|booleans?|false|strings?)\b.*\b(if|conditions?|truthiness)\b|""False"".*\bFalse\b"))
            return "That connects values to decisions. With lamp_lit = \"False\", an if condition runs because the string has characters. With lamp_lit = False, it skips that branch.";
        if (Is(@"\b(print|variables?)\b.*\b(arithmetic|expression|add|subtract|math)\b|\b(arithmetic|expression)\b.*\bprint\b"))
            return "Yes. print(reading + 1) computes and prints a new result while reading keeps its stored value.";

        // Cases 02–04 plural-aware topic rubber banding (guarded against ordinary confusion & lesson-definition queries).
        if (Is(@"\b(exceptions?|try\s*/?\s*except|bare\s+except)\b.*\b(catch|handle|specific|valueerror|keyerror|hides?|bugs?|bare|crash|skip|why|when)\b|\bwhy\b.*\b(bare\s+except|except:)\b"))
            return "Wrap only the risky line in try and catch the specific exception you expect, like ValueError or KeyError. A bare except: catches typos such as NameError too, hiding real bugs behind a fallback value.";
        if (Is(@"\b(classes?|objects?|__init__|methods?)\b.*\b(self|init|__init__|attributes?|instances?|blueprint|difference|create|store|work|use|methods?)\b|\bwhat\b.*\b(self|__init__)\b"))
            return "A class is a blueprint and each instance is an object built from it. __init__(self, ...) sets attributes on self when the object is created, and methods accept self so they can read or format that instance's own data.";
        if (Is(@"\b(modules?|imports?|json|os\.environ)\b.*\b(use|work|loads|parse|env(?:ironment)?|config|token|secret|key|api|status|standard\s+library)\b|\bhow\b.*\b(json\.loads|os\.environ|modules?)\b"))
            return "import loads a standard-library module: json.loads(text) turns a JSON string into Python dicts and lists, and os.environ.get(\"KEY\", \"\") reads configuration from the environment instead of hard-coding keys in source code.";
        if (Is(@"\b(dictionar(?:y|ies)|dicts?)\b.*\b(keys?|values?|get|missing|count|lookup|keyerror|store|use|work)\b|\b(dict\.get|\.get\(|keyerror)\b.*\b(dictionar(?:y|ies)|dicts?|missing|keys?)\b"))
            return "A dictionary maps each key to a value, such as counts[code] = counts.get(code, 0) + 1. Direct lookup d[key] raises KeyError when a key is absent, while d.get(key, default) returns a safe fallback.";
        if (Is(@"\bsets?\b.*\b(duplicates?|dedupe|unique|overlap|intersection|order|sort(?:ed)?|lists?|difference|compare|use|work)\b|\b(dedupe|duplicates?|intersection|unique)\b.*\bsets?\b"))
            return "A set keeps only unique values and makes overlap checks fast with set(a) & set(b) or .intersection(). Because sets have no fixed order, wrap the result in sorted(...) before printing.";
        if (Is(@"\btuples?\b.*\b(unpack(?:ing)?|lists?|change|immutable|pair|loops?|for|difference|use|work)\b|\bunpack(?:ing)?\b.*\btuples?\b"))
            return "A tuple groups fixed related fields like (code, side) and cannot be mutated in place. You can unpack each field directly in a loop—for code, side in rows—so both parts have clear names.";
        if (Is(@"\bfunctions?\b.*\b(return|print|scope|local|param(?:eter)?s?|arguments?|reuse|call|none|work|use)\b|\b(return|scope|local|param(?:eter)?s?)\b.*\bfunctions?\b"))
            return "A function defined with def receives values through its parameters and hands a result back with return. Without return, a function returns None even if it calls print(), and variables created inside it stay local to that function.";
        if (Is(@"\blists?\b.*\b(index(?:ing)?|slic(?:e|ing)|append|add|comprehensions?|filter|loops?|order|modify|change|first|last|work|use)\b|\b(index(?:ing)?|slic(?:e|ing)|append|comprehensions?)\b.*\blists?\b"))
            return "Lists keep items in order: items[0] reads the first element, items[-2:] slices the last two into a new list, items.append(x) adds to the end, and [x.strip() for x in parts if x.strip()] cleans and filters in one expression.";
        if (Is(@"\b(while|for)\b.*\bloops?\b|\bloops?\b.*\b(while|for|stop|sentinel|infinite|break|repeat|difference|when|work|use)\b|\bwhen\b.*\buse\b.*\b(while|for)\b"))
            return "Use a for loop when you already have a collection to walk through item by item. Use a while loop when you keep reading until a condition changes or a sentinel value arrives—and make sure the loop updates that condition so it can stop.";
        if (Is(@"\b(f-?strings?|format(?:ting)?)\b.*\b(strings?|variables?|numbers?|braces?)\b|\b(convert|cast|turn)\b.*\b(strings?|input)\b.*\b(int|integers?|numbers?)\b|\bstrings?\b.*\b(compare|comparison|==|int|integers?|split|strip)\b"))
            return "Strings hold text, so \"12\" (str) is not equal to 12 (int). Convert digit strings with int(value) before numeric math or comparisons, use .split()/.strip() to clean text, and use f-strings like f\"Gauge {code}: {n}\" to format variables.";

        return null;
    }

    internal Task<DirectorReply> AskAsync(DirectorContext c, string question, CancellationToken token)
    {
        var task = TaskCard(c.SceneKey).At(2);
        var observation = Observe(c).At(2);
        bool Is(string pattern) => Regex.IsMatch(question, pattern, RegexOptions.IgnoreCase);
        bool guidance = IsOrdinaryGuidance(question);

        string? concept = guidance ? null : MatchRubberBand(question);
        if (concept != null)
        {
            var card = new DirectorCard("concept", concept + " Back at this desk: " + task.Text);
            return ChooseAsync(c, [card], question, card, token);
        }

        bool whyQuestion = c.SceneKey is "radio.contact" or "radio.date" &&
            Is(@"\bwhy\b[^?]*(?:closed station|station[^?]*answer|station[^?]*reply)");
        var why = new DirectorCard("why", c.SceneKey == "radio.contact"
            ? "An echo is still just the buffered call. A fresh hail tests for a live reply."
            : "The receiver establishes that a voice answered. Compare the station’s current log date with the evidence you’ve inspected.");
        IEnumerable<string> notebookPassages = FieldNotebook.LearningPassages(c.LessonLevel);
        if (c.UnlockedSkills is { Length: > 0 })
            notebookPassages = notebookPassages.Concat(FieldNotebook.SkillPassages(c.UnlockedSkills));
        var sources = c.UnlockedEvidence.Select((card, i) => new DirectorCard($"evidence-{i}", card))
            .Concat(notebookPassages
                .Where(card => !Regex.IsMatch(card, @"(?m)^(?:print\(|[a-z_]+\s*=)"))
                .Select((card, i) => new DirectorCard($"lesson-{i}", card))).ToArray();
        var priorities = whyQuestion ? new[] { why, task, observation } : new[] { task, observation };
        // Use the active task as the referent of short questions such as “what next?”
        bool choice = task.Id is "signals" or "decision" or "archive-decision" or "attribution" or "disposition";
        string query = guidance && choice
            ? "What happens under each choice, and what do I give up with each option? " + TaskCard(c.SceneKey).Question
            : guidance ? $"{question} I’m asking for the next action on this lead: {TaskCard(c.SceneKey).Question}"
            : whyQuestion ? "What does the reply establish, and what can I check about the station’s current date?" : question;
        var ranked = FieldReference.Prepare(sources.Select(card => card.Text).ToArray(), question).Cards
            .Select(passage => sources.First(card => card.Text == passage));
        var cards = priorities.Concat(ranked).DistinctBy(card => card.Text).Take(8).ToArray();
        return ChooseAsync(c, guidance ? [task] : cards, query, guidance ? task : whyQuestion ? why : null, token);
    }

    internal static string MissingFor(string scene) => scene switch
    {
        "radio.contact" or "radio.date" => Missing,
        "radio.route.operator" or "radio.route.archive" or "season.register" or "season.checker" or "season.loop"
            or "season.function" or "season.practice" or "season.finale" =>
                "The records you’ve uncovered don’t answer that yet. Check the evidence on this desk or try your next test.",
        _ when IsCaseLabScene(scene) =>
                "The records you’ve uncovered don’t answer that yet. Check the evidence on this desk or try your next test.",
        _ => "The records you’ve uncovered don’t answer that yet. Review the evidence on this desk."
    };

    private async Task<DirectorReply> ChooseAsync(DirectorContext c, DirectorCard[] cards, string query,
        DirectorCard? fallback, CancellationToken token)
    {
        var selected = token.IsCancellationRequested
            ? new FieldSelection(0, null, "", 0, false, false, true, null)
            : await select(cards.Select(card => card.Text).ToArray(), query, token).ConfigureAwait(false);
        if (selected.Cancelled || token.IsCancellationRequested)
            return new(c.SceneKey, c.TurnVersion, null, null, cards, selected with { Cancelled = true });

        var picked = selected.Index > 0 && selected.Index <= cards.Length ? cards[selected.Index - 1] : null;
        var card = picked ?? fallback;
        return new(c.SceneKey, c.TurnVersion, card?.Text ?? MissingFor(c.SceneKey), card?.Id, cards, selected, picked == null && fallback != null);
    }
}
