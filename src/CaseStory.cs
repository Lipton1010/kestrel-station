namespace Kestrel;

// Cases 02-04 narrative layer: lab framing, per-beat story obstacles and payoffs, extra-credit items, the
// Final Dossier filing and the earned "Complete Record" (Best) ending. Owned by the narrative track.
// Every string is safe at the stage it unlocks. SeasonStory.cs stays authoritative for the existing desk steps.
// Filing text varies by Route, First and Attribution on SeasonStory.Known. Disposition is not on Known; the
// filings do not rewrite it. See verification/redesign-build/cases-02-04/NARRATIVE.md.
internal static class CaseStory
{
    /// <summary>In-world framing for the lab gate on the SeasonDesk and the lab's header (caseId: case02/03/04, extra02/03/04).</summary>
    public static string LabIntro(string caseId) => caseId switch
    {
        CaseIds.Case02 =>
            "The register reader on Ada's cart still takes a hand-copied mark, and the carbon under the blotter is already smudging where fingers rest. A figure that arrives as text will not add, and a match made by eye will not hold when the next class copies it. The annex needs a reader that can take an entry, tell one kind of slip from another, and print a line someone else can check. Until it can, the object in front of you is only a story the room tells by hand.",
        CaseIds.Case03 =>
            "The van passes, the ferry slips and the dispatch strips are in different piles, and the desk can still hold only one record at a time. A second sighting of one mark will hide in the pile, or it will be counted as a second person, unless something can walk every row and hand back an answer. The shutdown needs a list, a named rule, and a count of what the paper actually repeats. These piles will not keep their order while you read them one slip at a time.",
        CaseIds.Case04 =>
            "Whatever you chose for the demonstration desk, the ridge hut's own log is still damaged: broken numbers, missing labels, and a packet the desk cannot read as a page. One bad line is enough to stop the whole copy, and a silent skip would hide the line the dossier needs. The final tool has to survive a damaged record, open a structured packet, and leave the station as an ordinary Python file. The hut will not retype the log.",
        CaseIds.Extra02 =>
            "The lab can read a clean batch. The drawer beside it cannot. An unfiled stack of carbon slips has no fixed length, and one of them does not sit cleanly with the others. This audit is the harder pass: no starter on the page, every slip checked, and the odd one set aside by a rule you write. The case moves on either way. This drawer does not.",
        CaseIds.Extra03 =>
            "The two channels are still giving their times in two handwritings. Holding the lines in a list will not, by itself, show which stamp belongs with which line. The correlator is a tool you build without a starter: a function, a count, and a parse strict enough that a stamp that moves and a stamp that repeats are not filed as the same event. The shutdown can finish without it. The timestamps will stay mixed until you separate them.",
        CaseIds.Extra04 =>
            "The circuit file in the hut archive is still unreadable, and the obstacle is not a black pen. It is a damaged packet: bad values, missing fields, and a seal the ordinary reader will not open. The diagnostic is a class you write yourself, one that reports a record it could not read instead of pretending the file was short. Practice can begin without it. That page stays shut until the class holds.",
        _ => "The tools on this desk are not ready for the papers in front of them. A hand copy will drift, and the next class will copy the drift."
    };

    /// <summary>Story obstacle this beat solves (1-3 sentences), shown above the concept text.</summary>
    public static string BeatFrame(string beatId) => Beat(beatId).Frame;

    /// <summary>Station Log line recorded once the beat passes (record-first, past tense, spoiler-safe at that stage).</summary>
    public static string BeatPayoff(string beatId) => Beat(beatId).Payoff;

    /// <summary>Recap payoff for a completed core lab: what the station desk gains.</summary>
    public static string Recap(string caseId) => caseId switch
    {
        CaseIds.Case02 =>
            "The records desk can take an entry, tell an issued slip from a punched one and from anything else, and print a line the annex can file. A clipped batch can be read until it ends, and the practice slips stay in their own tray when the real register is wheeled over.",
        CaseIds.Case03 =>
            "The shutdown desk can hold the slips in a list, walk every row, and call a named rule that returns a result without losing the tray. Repeated numbers, unmatched halves and messy lines can be separated before anyone files a passenger. The real tray is still unread.",
        CaseIds.Case04 =>
            "The ridge desk can open a damaged log without dropping the page, read a packet, and build a signal record. The tool that did it is a plain Python file the player can carry out. What it printed is a working copy. The unchecked papers from this route are still on the cart.",
        CaseIds.Extra02 =>
            "The annex gained a sealed-ledger audit. It can read an unfiled carbon batch to its end marker and set aside a slip that fails the check. The records-room case does not wait on it.",
        CaseIds.Extra03 =>
            "The shutdown desk gained a correlator. It can pair stamps across two channels and keep a stamp that moves distinct from a stamp that repeats. The shutdown case does not wait on it.",
        CaseIds.Extra04 =>
            "The ridge desk gained a circuit diagnostic. It can open a damaged packet record by record and leave a real fault visible. The final dossier does not wait on it.",
        _ => "The desk gained a check it can run again on a fresh pile."
    };

    /// <summary>Extra-credit item: display name, Station Log clue once earned, spoiler-free offline nudge before earned,
    /// and the evidence card text carried into Case 04.</summary>
    public static (string Name, string LogLine, string OfflineNudge, string Evidence) Item(string itemId) => itemId switch
    {
        CaseIds.RelayMonitor => (
            "Auxiliary Relay Monitor",
            RadioState.RelayClue,
            "Offline. Bring it online from Relay Diagnostics by checking the interlock yourself.",
            "Auxiliary Relay Monitor. The ridge copper carrier interlock shows a manual bypass held open from the relay hut. A second live relay line is bridged behind the station receiver. The card does not say who left the bypass open."),
        CaseIds.CarbonSeal => (
            "Carbon Seal Stamp",
            "CARBON SEAL STAMP RECOVERED. REDACTED TRANSFER LEDGER: the seal on the flood dispatch sheet was struck after the flood night, on a later pass of the page. The ledger names no passenger and no household.",
            "Offline. The annex still has a batch of unfiled carbon slips. A type-safe audit that reads until the end marker can set aside the slip that does not match its sheet.",
            "Carbon Seal Stamp. Redacted Transfer Ledger. The seal on the flood dispatch sheet was struck after the flood night, not on the night the water was still rising. The sheet the valley copied is that later pass. The ledger names no passenger and no household. The card says when the sheet changed. It does not say who changed it."),
        CaseIds.TimingSheet => (
            "Calibrated Tape Timing Sheet",
            "CALIBRATED TAPE TIMING SHEET RECOVERED. FREQUENCY CROSS-CHECK: the valley-speaker coughs match a test-drum patch filed under Hal Bell on ticket 441. Live-voice stamps sit in a separate column from the drum.",
            "Offline. Copper-line marks and drum marks are still in two piles. A tool of your own can pair stamps across the two channels.",
            "Calibrated Tape Timing Sheet. Frequency cross-check. Hal Bell patched the test drum to the valley speaker when the hut microphone failed. Ticket 441. His coughs are fixed on the drum. The other column is marked live and moves when a new question is asked. Hal died in 2010. He was not the ferry passenger. The sheet does not say who left the bypass connected."),
        CaseIds.WiringDossier => (
            "Master Wiring Dossier",
            "MASTER WIRING DOSSIER RECOVERED. CUSTODIAN'S SEALED KEY: the unredacted circuit file is open. Hal's note limits the bypass to until morning. No signature closes it.",
            "Offline. The ridge archive is damaged. A class that reads it record by record, and does not hide a bad line, can open the sealed circuit file.",
            "Master Wiring Dossier. Custodian's Sealed Key. Two circuits: the test drum feeds the valley speaker, and a separate copper pair runs to the telephone. Hal's note, in his hand, limits the patch to the night: good enough till morning. No later signature closes it. The 2011 demonstration desk left that drum on the public speaker. The key opens this page without copying an address onto the training shelf. The dossier does not name a living person as the one who left the bypass connected."),
        _ => (
            "Unfiled exhibit",
            "An exhibit was logged with no card written for it.",
            "Offline. This exhibit has no recovery note yet.",
            "No evidence card has been written for this exhibit.")
    };

    /// <summary>Final Dossier filing options at Case 04's resolution. Standard options are always available and shaped by
    /// prior choices; the Complete Record option is listed separately.</summary>
    public static (string Id, string Label, string Ending)[] StandardFilings(SeasonStory.Known known) =>
    [
        ("training-correction", "File the training correction", TrainingCorrection(known)),
        ("annex-holding", "Hold the full copy at the annex", AnnexHolding(known))
    ];

    /// <summary>Label + ending for the earned Complete Record filing (all CaseIds.CompleteRecordItems recovered).</summary>
    public static (string Label, string Ending) CompleteRecord(SeasonStory.Known known) =>
        ("File the Complete Record", CompleteRecordEnding(known));

    /// <summary>Spoiler-free note shown when the Complete Record option is locked (e.g. "2 of 4 verified pieces").</summary>
    public static string CompleteRecordLocked(int recovered, int total) =>
        $"Complete Record locked. {recovered} of {total} verified pieces recovered.";

    private readonly record struct BeatCopy(string Frame, string Payoff);

    private static BeatCopy Beat(string beatId) => beatId switch
    {
        "c2.tally" => new(
            "The register reader is handing back a figure as text. A digit stored as text will not add, and it will not pass a later check that expects a number. The clip behind this entry cannot be tallied until the reader's answer is converted.",
            "Register reader returned a figure as text. The desk converted it and tallied the clip as a number."),
        "c2.compare" => new(
            "Two marks have to be compared before Ada will pull a jacket: the mark on the object, and the mark the reader stored. Looking at the ink is not a comparison. Equal, unequal, and out of order are different findings, and the desk needs the true one rather than a glance.",
            "Compared the mark on the object with the mark the reader stored. Equal, unequal, and out of order now file as different results."),
        "c2.gate" => new(
            "A slip is reaching the certified pile because one fact on it is true, even when another mark on the same slip says it should wait. The gate has to require two facts together, accept either of two facts, or reject a fact. Until it can, a punched corner and a blank box are being treated as the same kind of yes.",
            "Set a gate on the practice tray. A slip now has to satisfy the combined marks, not a single yes."),
        "c2.sort" => new(
            "The slips on this clip cannot share one verdict. An issued fare, a punched pass, and a slip with no mate have to be able to leave on different lines, and a single test is sending them all down the first path. The desk needs a lane for this, a lane for that, and a lane for neither.",
            "Sorted the practice slips into separate lanes. An issued fare, a punched pass, and an unmatched slip no longer share one path."),
        "c2.report" => new(
            "Ada will not let the training copy be written by hand. The register mark and the lane have to appear in one printed line, filled from the values the script already holds, so a later class cannot drift a digit while copying. A line with the figures glued in place will be wrong on the next slip.",
            "Printed a report line from the values the script held. The training copy no longer depends on a hand-copied digit."),
        "c2.poll" => new(
            "The clip is thicker than the first slip. The reader offers another record each time it is asked, and then it offers an end marker that is not a record. A script that assumes a fixed count will miss the last carbon or invent a slip that was never there. The desk has to keep taking records until that marker, and it must not file the marker itself.",
            "Polled the reader until the end marker. Every practice slip in the clip was taken, and the marker was not filed."),
        "c2.recap" => new(
            "The reader, the lanes and the report are on the desk. Ada can wheel the real register over the object this route put in your hands. The practice slips stay in their tray. They are not the record you are about to open.",
            "Records-room lab closed. The desk can take an entry, sort a slip, and print a line. The real register is still unopened."),
        "c3.slips" => new(
            "The passes and the ferry slips are more papers than one name can hold. Order matters: a dock half, a boat half and a spare are not the same slip, and a pile with no list will be read in whatever order a hand lifts it. The shutdown needs those slips in one list the script can index, extend and slice.",
            "Laid the practice slips in a list. Dock half, boat half and spare can be reached by place instead of by memory."),
        "c3.filter" => new(
            "One transfer mark may appear on more than one row. If the desk prints only the first slip, a later sighting stays hidden. If it prints every word, the mark is buried. The desk has to walk every slip in the list and keep the transfer marks visible.",
            "Walked every slip in the practice list. Transfer marks stayed visible across the whole pile."),
        "c3.match" => new(
            "A rule copied under each slip is already drifting. The pairing has to become a function: it takes the slips it is given, and it returns what those slips support, so the next line can use that answer. A function that only prints, or that changes the tray from the inside, will not survive the spare Ada is about to set down.",
            "Moved the pairing rule into a function that returns a result. The tray was not rewritten from inside the rule."),
        "c3.scope" => new(
            "The spare is in danger of being counted, or of vanishing, because a name inside the function is the same name as the tray. The function may return a pair, and the caller may unpack that pair, but the names inside the function have to stay inside it. The tray you can see and the names the function uses are not the same shelf.",
            "Unpacked the function's pair at the caller. Names inside the function stayed inside it, and the spare remained on the tray."),
        "c3.tally" => new(
            "Walking the slips is not the same as counting them. Several rows can carry one transfer mark, and the desk needs a count for each mark, not another copy of the row. A dictionary can hold those counts. A count must not invent a passenger the papers do not repeat.",
            "Counted the practice transfers in a dictionary. Repeated marks added to a count instead of becoming extra passengers."),
        "c3.sets" => new(
            "The dock pile and the boat pile are not the same collection of marks. A mark on both is a different fact from a mark on only one, and a repeated mark is still one mark. The desk needs the marks with no duplicates, the ones in common, and the ones left over.",
            "Separated dock marks from boat marks. Marks in common and marks left over are now different facts, with duplicates collapsed."),
        "c3.parse" => new(
            "The slips are not clean values. They are lines with extra spaces, a status word, a transfer mark and a time, and the parts the desk needs are stuck in the string. Splitting and stripping have to pull the fields out, and a comprehension has to do it for the whole pile. A hand-copied field will drift. The line itself is the record.",
            "Parsed the practice lines into fields. Extra spaces and stuck-together words no longer decide what the desk files."),
        "c3.recap" => new(
            "The piles can be held, walked and counted. The real slips are not this practice set. Whatever these numbers did, the tray on the shutdown desk still has to be read for itself.",
            "Shutdown lab closed. The desk can list, walk, pair and count. The real tray has not been filed."),
        "c4.salvage" => new(
            "A line in the hut log has a mark where a number should be. Converting the whole log in one gesture loses the bad line and everything after it. The desk has to catch that bad value, keep the lines that are real, and leave a visible note where the bad one was.",
            "Salvaged the hut log past a bad number. The damaged line was noted, and the lines after it were kept."),
        "c4.keys" => new(
            "Another record is missing a label the rest of the log has. Asking for that label on this record stops the copy. The missing label is a fact about that record, not a reason to abandon the file. The desk has to catch the absence and say which record had the hole.",
            "Caught a record that lacked a label. The hole was logged against that record, and the rest of the file stayed open."),
        "c4.catch" => new(
            "A catch that grabs every error will make a real bug look like a damaged line. Only a bad number and a missing label are damage in this log. Anything else has to stay visible, under its own name, or Ada will certify a hole she cannot see.",
            "Limited the catch to a bad number and a missing label. Any other fault stayed visible."),
        "c4.packet" => new(
            "The hut did not send a page. It sent a structured packet, the kind a log can store and a script can open as data, not as a string split by hand. Inside it are named fields. Until the packet is opened that way, the dossier is a paragraph the desk cannot check.",
            "Opened the hut packet as structured data. Named fields can be read without splitting the page by hand."),
        "c4.record" => new(
            "Each signal in that packet has to be one thing the desk can pass on: where it came from, the stamp it carries, and the words. The station's class for that is SignalRecord. It has to take those parts when it is created, and a method on it has to answer something the raw packet will not be asked twice. Loose names will not survive the next packet.",
            "Built a SignalRecord from a packet line, with its source, stamp and words set at creation. A method on the record answered for it."),
        "c4.request" => new(
            "The hut is offline. The tool still has to send a request and read a response: a status, and a body only when the status says the record is there. A missing page, a damaged page and a page that is present cannot share one status. Which hut the tool asks is a setting outside the script, read the way a program reads its environment, not a hut name buried in the source.",
            "Sent an offline request and filed the status that came back. The hut setting was read from outside the script."),
        "c4.dossier" => new(
            "The pieces have to work as one tool you can take out of the station. Open the packet, build a signal record for each line, catch the damaged ones without hiding a real fault, and print a dossier a stranger could read. There is no starter on this beat. The ridge papers already have their reading. This tool is the copy that can leave the desk.",
            "A standalone tool printed a ridge dossier from the damaged log. It ran without a starter and kept damaged lines visible."),
        "c4.recap" => new(
            "The hut log can be opened without losing a bad line, and the tool that did it can leave the station. What it printed is a working copy, not the last word on these papers. The unchecked records from this route are still on the cart.",
            "Ridge lab closed. The desk can salvage a log, open a packet, and carry the tool out. Unchecked route papers remain."),
        "ec2.audit" => new(
            "The unfiled drawer is not the practice clip. It has no listed length, the figures may arrive as text, and one slip does not satisfy the same checks as the rest. You write the audit with no starter. The case will not tell you which slip is the odd one. The end marker is not a slip.",
            "Sealed-ledger audit finished. An unfiled carbon batch was read to the end marker, and the slip that failed the check was set aside."),
        "ec2.drill" => new(
            "The full drawer stopped you. Ada pulls a few slips from it, not the whole batch, so you can repair the check that failed: a figure stored as text, or a read that never reached the end marker. The odd slip stays in the drawer. This small pile only teaches the check.",
            "Corrective drill passed on a short carbon batch. The check held. The drawer itself was left as it was."),
        "ec2.fresh" => new(
            "A new batch, not the one you just drilled. Same kind of check, different slips, no starter. If it holds, Ada logs the exhibit the full audit would have logged, and she logs it once.",
            "Fresh ledger check passed on a new batch. The exhibit was logged once."),
        "ec3.correlate" => new(
            "Two channels, one pile of raw lines each. A stamp that always lands in the same place is not the same fact as a stamp that follows a question asked tonight. Write a function that parses the lines, counts across them, and returns the pairing. No starter. The desk will not say which column is which.",
            "Dual-channel correlation finished. Stamps from the two piles were paired by a function that returned the result."),
        "ec3.drill" => new(
            "The correlator stopped on a parse or a count. Ada copies a few lines from each channel and covers the rest. Repair the function that should return one pairing, and do not let a name inside it replace either pile.",
            "Corrective drill passed on a short pair of channels. The correlator returned a pairing without replacing the piles."),
        "ec3.fresh" => new(
            "New lines, still two channels, no starter. The rule is the one you just repaired. If it holds, Ada logs the same exhibit, once.",
            "Fresh correlation passed on new lines. The exhibit was logged once."),
        "ec4.diagnostic" => new(
            "The sealed circuit file is a damaged packet, not a short one. Write a class that builds itself from that packet, catches a bad value and a missing field, and reports the record it could not read. Any other fault has to stay visible. No starter. Skipping a bad record is not the same as opening the page.",
            "Circuit diagnostic finished. A class read the damaged packet, reported the records it could not take, and left other faults visible."),
        "ec4.drill" => new(
            "The diagnostic hid a fault, or it dropped a bad record without saying so. Ada hands you one small packet with two kinds of damage: a value that is not a number, and a field that is not there. Catch those two. Let any other fault keep its name.",
            "Corrective drill passed on one damaged packet. Bad values and missing fields were reported, and other faults stayed visible."),
        "ec4.fresh" => new(
            "A second damaged packet. Same class of faults, different text, no starter. If it holds, Ada logs the exhibit the diagnostic would have logged, and she logs it once.",
            "Fresh diagnostic passed on a second packet. The exhibit was logged once."),
        _ => new(
            "The desk is waiting on a record it can check.",
            "A desk record was checked and entered in the station log.")
    };

    private const string DeskLeft =
        "The copper emergency phone keeps its own line. This filing does not change what you already chose for the demonstration desk.";

    private static string TrainingCorrection(SeasonStory.Known known) => Prose(
        "Ada pins a one-page correction to the training shelf. " + ReadingSentence(known) + " " +
        (known.CountFiled
            ? "The next class will not be taught that everyone had left."
            : "The next class will be taught only what this page actually shows."),
        RouteSentence(known) + " " + TrainingQuote(known) + " " + FareSentence(known),
        MaeSentence(known) + " " + TrainingIris(known) + " " + TrainingCustody(known),
        "The correction is where the next class will find it, on the shelf, in one page. " + DeskLeft);

    private static string AnnexHolding(SeasonStory.Known known) => Prose(
        known.CountFiled
            ? "Ada files the long copy in the annex and shuts the drawer. The training shelf gets only the short correction: the hut was not empty, and the all-clear is not the whole of the night. A visitor who wants the voices asks her and sits with the door shut."
            : "Ada files the long copy in the annex and shuts the drawer. The shelf gets only the short correction this desk can already support. A visitor who wants the rest asks her and sits with the door shut.",
        ReadingSentence(known) + " " + RouteSentence(known) + " " + AnnexQuote(known) + " " + FareSentence(known),
        MaeSentence(known) + " " + AnnexIris(known) + " " + AnnexCustody(known),
        "The shelf can correct the false lesson. It cannot be copied onto a roster. That was Ada's condition, and the filing keeps it. " + DeskLeft);

    private static string CompleteRecordEnding(SeasonStory.Known known) => Prose(
        "Ada lays four exhibits on the blotter and will not file the complete record without all of them. They are the Auxiliary Relay Monitor, the Carbon Seal Stamp and the Redacted Transfer Ledger it opened, the Calibrated Tape Timing Sheet, and the Master Wiring Dossier, which the Custodian's Sealed Key unlocked.",
        "The monitor's readout is cited as it was logged: a manual bypass held open from the ridge relay hut, and a second live line bridged behind the receiver. It still does not name the person who left the bypass open.",
        "The ledger shows the flood dispatch sheet was sealed again after the flood night. The all-clear the valley learned was copied from that later pass. The ledger names no household.",
        "The timing sheet names Hal Bell. He patched the test drum to the valley speaker under ticket 441 when the hut microphone failed, and he coughed twice before the words “hut empty.” Those coughs stay on the drum. The copper-line stamps are marked live. Hal died in 2010. He was not the passenger on transfer 62, and the sheet does not say he left the bypass connected.",
        "The wiring dossier is the signed handover the repair box did not have. Hal's note limits the patch to the night: good enough till morning. No later signature closes it. The 2011 demonstration desk left that drum on the public speaker. The dossier stops where the signature stops. It does not name the person who left the bypass connected. The key let Ada open that page without copying an address onto the training shelf.",
        ReadingSentence(known) + " " + RouteSentence(known),
        Identification(known) + " " + CompleteQuote(known) + MugSentence(known),
        "That is the station's history, and it clears the people who carried it. Iris was not a spare mug and not an empty hut. She stayed to answer the phone. Ada, who signed the 2011 inventory as a junior clerk, had already separated the sound drum from the dated reel, and she kept the households off every public copy. The signed circuit file is what she did not have then. Mae bought the fare to come back for her daughter. The bridge went. She kept what she had for years. Nobody in this record volunteered to be left behind.",
        MaeSentence(known) + " The next class will be taught the night as the papers have it, and not the louder voice alone. " + DeskLeft);

    private static string ReadingSentence(SeasonStory.Known known) => known.CountFiled
        ? "The filed reading is on the page: the copper-line voice was speaking tonight, the all-clear is the sound drum, and the paired slips confirm one passenger on transfer 62."
        : "No reading has been filed, so the page does not say which voice is speaking tonight, and it does not give a passenger count.";

    private static string FareSentence(SeasonStory.Known known) => known.CheckerRepaired
        ? "Beside it, the checker you repaired: an issued fare is unused, and only a punched record counts as boarded."
        : "The checker is not pinned, so the page does not treat a fare as a boarding.";

    private static string RouteSentence(SeasonStory.Known known) => (known.Route, known.First) switch
    {
        ("operator", true) =>
            "Incident tape 17 stays in the file. The dispatcher's first entry, the louder voice she wrote down, remains legible under the correction. The register cited from that box is D8.",
        ("operator", false) =>
            "The carbon stays under Mae's spare key. The mark on it is 62 / 00:12. The destination left with the top sheet.",
        ("archive", true) =>
            "Mileage page V4 stays with Mae: one trip down, the bridge closed, the return left blank, and the pencilled word FERRY where a second trip is not written. The replacement copy has the addresses taken out.",
        ("archive", false) =>
            "Jacket A62 stays sealed. The dock half is the page Ada opened with you: one passenger, no name. A reader can match the torn edge in her presence.",
        _ =>
            "The page cites only the papers this save has actually filed. It does not supply a register this desk never opened."
    };

    private static string TrainingQuote(SeasonStory.Known known) => known.PrivateDraft
        ? "The only words in Iris’s name on the shelf are the six she initialled: “I stayed to answer the phone.”"
        : known.CountFiled
            ? "Ada’s public line reads “Fourth evacuee, transfer 62.” The line for a name is empty."
            : "Ada certifies no name. She does not write a passenger count the slips have not confirmed.";

    private static string AnnexQuote(SeasonStory.Known known) => known.PrivateDraft
        ? "Iris’s six words are in the annex copy, in her hand, and they are not printed on the shelf card."
        : known.CountFiled
            ? "The annex copy carries Ada’s excerpt: one passenger, transfer 62, with the card still over the name."
            : "The annex copy names no one, and it gives no count the slips have not confirmed.";

    private static string CompleteQuote(SeasonStory.Known known) => known.PrivateDraft
        ? "She leaves her sentence as she first wrote it: “I stayed to answer the phone.” She signs her name under the four exhibits."
        : known.CountFiled
            ? "The training card is unchanged: “Fourth evacuee, transfer 62,” and an empty line for a name. On the annex page of this record, and only there, Iris signs the six words she will own: “I stayed to answer the phone.” She signs them under the four exhibits. The shelf does not gain her name."
            : "No public count is written on the card, because this save has not filed one. Her name is not added to the shelf.";

    private static string TrainingIris(SeasonStory.Known known) => known.PrivateDraft
        ? "She asked that those words be used as written. The shelf does not improve them."
        : "Her name is not on the training card. The excerpt promised that, and this filing keeps the promise.";

    private static string AnnexIris(SeasonStory.Known known) => known.PrivateDraft
        ? "She can hear her sentence in the annex, read as she wrote it. The shelf card does not carry it."
        : "Her name stays off both the shelf and the public excerpt. The annex holding does not smuggle it onto a card.";

    private static string TrainingCustody(SeasonStory.Known known) => (known.Route, known.First) switch
    {
        ("operator", true) =>
            "The dispatcher countersigns the correction to incident 17 and leaves her first entry legible, so the mistake and the repair are both on the page the class sees.",
        ("operator", false) =>
            "The public page cites the carbon's number and time. It does not transcribe what Iris said on the headphones.",
        ("archive", true) =>
            "The shelf correction carries no addresses. In Ada's hand it also says that an earlier copy went out with them still on it, and that nobody knows who kept that copy.",
        ("archive", false) =>
            "The shelf correction has no names and no addresses. The jacket stays sealed.",
        _ => "Nothing is added for a route this save did not take."
    };

    private static string AnnexCustody(SeasonStory.Known known) => (known.Route, known.First) switch
    {
        ("operator", true) =>
            "The dispatcher's countersignature stays in the annex with tape 17. The shelf does not replay the two voices.",
        ("operator", false) =>
            "The carbon goes back under the spare key. The annex holding records that it was read. It is not a transcript of the private line.",
        ("archive", true) =>
            "Mae's sister's address is on neither copy in this room. The first copy, the one already published, is named as a gap and is not reprinted.",
        ("archive", false) =>
            "The jacket stays sealed. What Ada will show is the excerpt, door shut, edges matched, names left inside.",
        _ => "The annex holds only what this save has already handled."
    };

    private static string MaeSentence(SeasonStory.Known known) => known.PrivateDraft && known.AboardHeard
        ? "Mae rests a hand on the desk. “I kept wondering how my daughter got down after the bridge went. Now I know what the pilot did.”"
        : "Mae rests a hand on the desk. “I kept wondering whether anybody came down after the bridge went. I can put that part to rest.”";

    private static string Identification(SeasonStory.Known known)
    {
        string papers = known.CountFiled
            ? "Read together, the four exhibits put one live voice in the hut after the drum's all-clear, and one passenger on transfer 62 after the bridge closed. Three staff went down in Mae's van. The fare she bought was a reservation, not a seat filled."
            : "The four exhibits are cited in full. They are not used to invent a passenger count this save never filed.";
        string voice = known.AboardHeard
            ? " Iris had already said, on the copper line, that the pilot let her aboard. The record quotes her. It does not invent a second version."
            : " The record does not put the crossing in Iris's mouth. It shows the papers, and it says what those papers show.";
        return papers + voice;
    }

    private static string MugSentence(SeasonStory.Known known) => known.Mug switch
    {
        "location" => " The kitchen photograph still shows mugs and no faces. The complete record does not pretend otherwise.",
        "question" => " The chipped mug is on the desk because she answered for it on the copper line. The record cites her answer, not a face in a photograph.",
        _ => ""
    };

    private static string Prose(params string[] paragraphs) =>
        string.Join("\n\n", paragraphs.Where(static p => p.Length > 0));
}
