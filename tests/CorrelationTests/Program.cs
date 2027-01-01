using System;
using System.Collections.Generic;
using System.Linq;
using ToucanTally.Events;
using ToucanTally.Formatting;
using System.Numerics;
using ToucanTally.Rendering;

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

var periodicArg = Array.IndexOf(args, "--periodic-report");
if (periodicArg >= 0)
{
    if (periodicArg + 1 >= args.Length) throw new ArgumentException("--periodic-report requires a recording path");
    PeriodicObservationReport.Print(args[periodicArg + 1]);
    return;
}

var captureArg = Array.IndexOf(args, "--capture-report");
if (captureArg >= 0)
{
    if (captureArg + 1 >= args.Length)
        throw new ArgumentException("--capture-report requires a log file path");
    CaptureReport.Print(args[captureArg + 1]);
    return;
}

var compareArg = Array.IndexOf(args, "--compare-reference");
if (compareArg >= 0)
{
    if (compareArg + 2 >= args.Length)
        throw new ArgumentException("--compare-reference requires a capture and normalized TSV reference");
    RecordedValidation.Compare(args[compareArg + 1], args[compareArg + 2]);
    return;
}

var replayArg = Array.IndexOf(args, "--replay-capture");
if (replayArg >= 0)
{
    if (replayArg + 1 >= args.Length)
        throw new ArgumentException("--replay-capture requires a capture path");
    RecordedValidation.Replay(args[replayArg + 1]);
    return;
}

var correlationReplayArg = Array.IndexOf(args, "--replay-correlation");
if (correlationReplayArg >= 0)
{
    if (correlationReplayArg + 1 >= args.Length)
        throw new ArgumentException("--replay-correlation requires a complete correlation capture path");
    CorrelationReplay.RunFile(args[correlationReplayArg + 1]);
    return;
}

Check(PeriodicIconAlias.Find("Nascent Glint") == (16464u, "Nascent Flash"), "Recipient status uses Nascent Flash action icon");
Check(PeriodicIconAlias.Find("Nascent Flash") == (16464u, "Nascent Flash"), "Self status uses Nascent Flash action icon");
Check(PeriodicIconAlias.Find("Doton") == (2270u, "Doton"), "Preserve Doton player-facing icon alias");
var notificationIndex = new StatusIconIndex();
notificationIndex.AddPlayerAction("Sprint", 50, 100);
notificationIndex.AddPlayerAction("Sprint", 50, 101);
notificationIndex.AddGeneralAction("Sprint", 3, 102);
Check(notificationIndex.Resolve(50, "Sprint").Icon == 102 && notificationIndex.GeneralIconForAction(3) == 102,
    "General actions use the canonical hotbar icon without a per-status alias");
notificationIndex.AddPlayerAction("Applying Ability", 500, 300);
Check(notificationIndex.Resolve(500, "Different Status Name").Icon == 300, "Direct sheet link resolves differently named status");
notificationIndex.AddPlayerAction("Applying Ability II", 500, 301);
notificationIndex.AddPlayerAction("Different Status Name", 0, 302);
Check(notificationIndex.Resolve(500, "Different Status Name").Icon == 0, "Ambiguous linked actions do not guess by name");
notificationIndex.AddPlayerAction("Same Name", 0, 400);
notificationIndex.AddPlayerAction("Same Name", 0, 400);
Check(notificationIndex.Resolve(501, "same name").Icon == 400, "Duplicate rows with a single shared icon are unambiguous");
notificationIndex.AddPlayerAction("Same Name", 0, 401);
Check(notificationIndex.Resolve(501, "Same Name").Icon == 0, "Conflicting player icons fall back to status");
notificationIndex.AddPlayerAction("Placeholder", 502, 405);
Check(notificationIndex.Resolve(502, "Placeholder").Icon == 0 && notificationIndex.Resolve(503, "Unknown").Icon == 0,
    "Placeholder or missing action icon does not replace genuine status icon");
notificationIndex.AddPlayerAction("Follow-up Ability", 0, 600, 700);
Check(notificationIndex.ProcIconForStatus(700) == 600 && notificationIndex.Resolve(700, "Other Name").Icon == 0,
    "Proc links resolve only in smart mode, not the granting-action index");
notificationIndex.AddPlayerAction("Different Follow-up", 0, 601, 700);
Check(notificationIndex.ProcIconForStatus(700) == 0, "Ambiguous proc links do not guess an enabled ability");
var rankedIcons = new StatusIconIndex();
rankedIcons.AddPlayerAction("Collective Unconscious", 801, 8010, learned: false);
rankedIcons.AddPlayerAction("Collective Unconscious", 801, 8011, learned: false);
rankedIcons.AddPlayerAction("Collective Unconscious", 0, 8012);
Check(rankedIcons.Resolve(801, "Collective Unconscious").Icon == 8012, "Learned action beats ambiguous internal links");
rankedIcons.AddPlayerAction("Collective Unconscious", 801, 8012);
rankedIcons.AddPlayerAction("Collective Unconscious", 801, 8013, learned: false);
Check(rankedIcons.Resolve(801, "Collective Unconscious").Icon == 8012, "Internal rows cannot displace learned links");
rankedIcons.AddPlayerAction("Another learned action", 801, 8014);
Check(rankedIcons.Resolve(801, "Collective Unconscious").Icon == 8012 &&
    rankedIcons.Resolve(801, "Unknown").Icon == 0, "Exact linked name resolves only matching learned links");
Check(GameDataRules.GrantingActionName("Opposition") == "Celestial Opposition" &&
    GameDataRules.GrantingActionName("Wheel of Fortune") == "Collective Unconscious" &&
    GameDataRules.GrantingActionName("Unknown") == string.Empty, "Validated differently named status aliases");
var grantingIcons = new StatusIconIndex();
grantingIcons.AddPlayerAction("Collective Unconscious", 0, 9001);
grantingIcons.AddPlayerAction("Collective Unconscious", 0, 9002, learned: false);
grantingIcons.AddPlayerAction("Wheel of Fortune", 902, 9003, learned: false);
Check(grantingIcons.LearnedIconForName(GameDataRules.GrantingActionName("Wheel of Fortune")) == 9001,
    "Differently named HoT resolves the granting action, not the effect helper icon");
var notificationMemory = new StatusNotificationMemory();
notificationMemory.Remember(50, 3, 1, 100);
Check(notificationMemory.Gain(50, 0, 1, 150) == 3 && notificationMemory.Fade(50) == 3,
    "Observed buff or debuff action survives through fade");
Check(notificationMemory.Fade(50) == 0 && notificationMemory.Gain(50, 0, 1, 200) == 0,
    "Consumed evidence cannot leak to unrelated later gains");
notificationMemory.Remember(50, 3, 1, 100);
Check(notificationMemory.Gain(50, 0, 1, 10_101) == 0, "Expired pending action cannot label a new gain");
notificationMemory.Remember(50, 3, 1, 100);
Check(notificationMemory.Gain(50, 0, 2, 150) == 0, "Different known source cannot borrow pending evidence");
notificationMemory.Remember(50, 3, 1, 100);
Check(notificationMemory.Gain(50, 4, 1, 150) == 4 && notificationMemory.Fade(50) == 4,
    "Explicit screen action takes precedence and persists for fade");
notificationMemory.Remember(50, 3, 1, 100);
Check(notificationMemory.Gain(51, 10, 1, 150) == 10 &&
    notificationMemory.Gain(51, 0, 1, 200) == 10 &&
    notificationMemory.Gain(51, 0, 0, 250) == 10 &&
    notificationMemory.Fade(51) == 10, "Refresh preserves applying action until fade");
Check(notificationMemory.Gain(52, 10, 1, 150) == 10 &&
    notificationMemory.Gain(52, 0, 2, 200) == 0 &&
    notificationMemory.Fade(52) == 0, "Different known source clears active evidence");
notificationMemory.Clear();
Check(notificationMemory.Gain(50, 0, 1, 150) == 0, "Clearing zone/session state removes icon evidence");
Check(PeriodicIconAlias.Find("Bloodwhetting").ActionId == 0 && PeriodicIconAlias.Find("Stem the Tide").ActionId == 0
    && PeriodicIconAlias.Find(null).ActionId == 0, "Unrelated or missing statuses are not aliased");
// Healing symbols are an optional, presentation-only setting.
List<Segment> ComposeLabel(CombatEvent e, bool hideSymbols)
{
    var segments = new List<Segment>();
    if (e.Amount > 0) segments.Add(new Segment("+100", Vector4.One));
    LabelComposer.Append(segments, e, Vector4.One, hideSymbols);
    return segments;
}
foreach (var category in new[] { EventCategory.IncomingHeal, EventCategory.OutgoingHeal })
{
    var regen = new CombatEvent { Category = category, Label = "Regen", LabelIsSkill = false, Amount = 100, IsTick = true };
    var estimatedRegen = new CombatEvent { Category = category, Label = "~ Regen", LabelIsSkill = false, Amount = 100, IsTick = true };
    var namedHeal = new CombatEvent { Category = category, Label = "~ Whispering Dawn", Amount = 100, IsTick = true };
    Check(ComposeLabel(regen, false).Any(s => s.Symbol == SegmentSymbol.Regen)
        && ComposeLabel(estimatedRegen, false).Count(s => s.Symbol != SegmentSymbol.None) == 2,
        "Default healing label geometry remains visible");
    Check(ComposeLabel(regen, true).Count == 1 && ComposeLabel(estimatedRegen, true).Count == 1,
        "Hidden Regen and estimate symbols leave just the amount, with no trailing space");
    var namedSegments = ComposeLabel(namedHeal, true);
    Check(namedSegments.Count == 2 && namedSegments[1].Text == " Whispering Dawn"
        && namedSegments[1].Symbol == SegmentSymbol.None && namedHeal.Label == "~ Whispering Dawn",
        "Named estimated heal retains name, spacing and original provenance");
    Check(ComposeLabel(namedHeal, false).Any(s => s.Symbol == SegmentSymbol.Estimate),
        "Default named heal still shows its estimate symbol");
    var directHeal = new CombatEvent { Category = category, Label = "Cure II", Amount = 100 };
    Check(ComposeLabel(directHeal, true).SequenceEqual(ComposeLabel(directHeal, false)),
        "Ordinary direct healing text is unchanged");
    var noAmount = new CombatEvent { Category = category, Label = "~ Regen", LabelIsSkill = false };
    Check(ComposeLabel(noAmount, true).Single().Text == "Regen", "A label-only event does not become blank");
}
var estimatedDamage = new CombatEvent { Category = EventCategory.OutgoingDamage, Label = "~ Combust III", Amount = 100, IsTick = true };
Check(ComposeLabel(estimatedDamage, true).SequenceEqual(ComposeLabel(estimatedDamage, false))
    && ComposeLabel(estimatedDamage, true).Any(s => s.Symbol == SegmentSymbol.Estimate),
    "Hiding healing symbols never suppresses damage estimate markers");

// Bundled font choices survive versioned plugin installation directories.
Check(BundledFonts.Choices.Length == 2 && BundledFonts.DisplayName(BundledFonts.VI) != null
    && BundledFonts.DisplayName(BundledFonts.XIII) != null,
    "Only VI and XIII are bundled font choices");
Check(BundledFonts.Resolve(BundledFonts.XIII, "v2") == System.IO.Path.Combine("v2", "Fonts", "Bundled", "ChakraPetch-BoldItalic.ttf"),
    "XIII-inspired italic face resolves relative to the installed assembly");
Check(BundledFonts.Resolve(BundledFonts.VI, "v1") == System.IO.Path.Combine("v1", "Fonts", "Bundled", "FinalFantasy36-Regular.ttf")
    && BundledFonts.Resolve(BundledFonts.VI, "v2") == System.IO.Path.Combine("v2", "Fonts", "Bundled", "FinalFantasy36-Regular.ttf"),
    "VI font identifiers survive installation upgrades");
Check(BundledFonts.NormalizeSelection("bundled:silkscreen-bold") == BundledFonts.VI
    && BundledFonts.Resolve("bundled:silkscreen-bold", "v2") == BundledFonts.Resolve(BundledFonts.VI, "v2"),
    "Existing VI selections use the replacement font");
foreach (var retired in new[] { "bundled:retired-font", "local:retired-font" })
{
    Check(BundledFonts.NormalizeSelection(retired) == string.Empty
        && BundledFonts.Resolve(retired, "v2") == string.Empty
        && BundledFonts.DisplayName(retired) == null, "Removed font falls back to the game font: " + retired);
}
Check(BundledFonts.NormalizeSelection(null) == string.Empty, "Empty saved font uses the game font");
Check(BundledFonts.NormalizeSelection("myfont.ttf") == "myfont.ttf"
    && BundledFonts.Resolve("myfont.ttf", "v2") == "myfont.ttf", "Existing custom font paths are preserved");
Check(string.IsNullOrEmpty(BundledFonts.Resolve(BundledFonts.VI, null)), "Missing assembly directory safely falls back");

// The text box validates the exact same resolved path as the renderer.
var fontTestDirectory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), System.Guid.NewGuid().ToString("N"));
var fontTestPath = BundledFonts.Resolve("bundled:chakra-petch-bold-italic", fontTestDirectory);
try
{
    Check(!BundledFonts.Exists("bundled:chakra-petch-bold-italic", fontTestDirectory),
        "Missing bundled font is reported accurately");
    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(fontTestPath)!);
    System.IO.File.WriteAllText(fontTestPath, "test fixture; file existence only");
    Check(BundledFonts.Exists("bundled:chakra-petch-bold-italic", fontTestDirectory)
        && BundledFonts.Exists(fontTestPath, null), "Bundled identifier and custom path both validate");
}
finally
{
    if (System.IO.Directory.Exists(fontTestDirectory)) System.IO.Directory.Delete(fontTestDirectory, true);
}

// Floating numbers are a routing and visual policy, never a new combat event source.
var rollingHit = new CombatEvent { Category = EventCategory.OutgoingDamage, Amount = 12345, TargetId = 42 };
var rollingHeal = new CombatEvent { Category = EventCategory.OutgoingHeal, Amount = 12345, TargetId = 42 };
var rollingSelfHeal = new CombatEvent { Category = EventCategory.IncomingHeal, Amount = 5123, TargetId = 43 };
var rollingHot = new CombatEvent { Category = EventCategory.OutgoingHeal, Amount = 540, TargetId = 44, IsTick = true };
var rollingShield = new CombatEvent { Category = EventCategory.OutgoingShield, Amount = 550, TargetId = 44 };
var rollingIncomingDamage = new CombatEvent { Category = EventCategory.IncomingDamage, Amount = 500, TargetId = 43 };
foreach (var placement in new[] { DamageTextPlacement.FollowEnemy, DamageTextPlacement.ImpactPosition })
{
    Check(DamageTextMotion.Separate(rollingHit, placement, false) && DamageTextMotion.Separate(rollingHit, placement, true),
        "Outgoing damage floats independently of healing option");
    foreach (var sampleHeal in new[] { rollingHeal, rollingSelfHeal, rollingHot })
    {
        Check(DamageTextMotion.Separate(sampleHeal, placement, true) && !DamageTextMotion.Separate(sampleHeal, placement, false),
            "Incoming, outgoing and periodic heals float individually only when enabled");
        Check(!DamageTextMotion.Separate(sampleHeal, DamageTextPlacement.ScrollAreas, true)
            && DamageTextMotion.IsAnimatedNumber(sampleHeal, true) && !DamageTextMotion.IsAnimatedNumber(sampleHeal, false),
            "Heal animation is optional and independent of world placement");
    }
    Check(!DamageTextMotion.Separate(rollingShield, placement, true)
        && !DamageTextMotion.Separate(rollingIncomingDamage, placement, true)
        && !DamageTextMotion.Separate(new CombatEvent { Category = EventCategory.IncomingHeal, Amount = 0 }, placement, true),
        "Standalone shields, incoming damage and zero heals retain existing routing");
}
Check(!DamageTextMotion.Separate(rollingHit, DamageTextPlacement.ScrollAreas, true),
    "Scroll area mode retains existing merging");
var animatedHeal = new DamageNumber(12345, ToucanTally.NumberFormat.Full, DamageNumberAnimation.CountUp, 0.4f, "+");
Check(animatedHeal.Frame(0f, 1.2f).Text == "+0" && animatedHeal.Frame(0.2f, 1.2f).Text!.StartsWith("+")
    && animatedHeal.Frame(0.4f, 1.2f).Text == null,
    "Rolling healing preserves the positive sign and restores the original formatted number at settlement");
var animatedOverheal = new DamageNumber(8000, ToucanTally.NumberFormat.Full, DamageNumberAnimation.CountUp, 0.4f, "+", 4000);
Check(animatedOverheal.Frame(0f, 1.2f).OverhealText == " (0 over)"
    && animatedOverheal.Frame(0.2f, 1.2f).Text == "+1,000"
    && animatedOverheal.Frame(0.2f, 1.2f).OverhealText == " (500 over)"
    && animatedOverheal.Frame(0.4f, 1.2f).OverhealText == null,
    "Partial overheal counts up in sync with the main number and restores its final suffix");
var animatedFullOverheal = new DamageNumber(8000, ToucanTally.NumberFormat.Full, DamageNumberAnimation.CountUp, 0.4f, "+", 8000);
Check(animatedFullOverheal.Frame(0.2f, 1.2f).OverhealText == " (1,000 over)"
    && animatedHeal.Frame(0.2f, 1.2f).OverhealText == null,
    "Full overheal counts up as well; hidden or absent overheal has no suffix override");
Check(new DamageNumber(8000, ToucanTally.NumberFormat.Full, DamageNumberAnimation.ImpactPop, 0.4f, "+", 4000)
        .Frame(0.1f, 1.2f).OverhealText == null, "Impact animation retains the original suffix");
foreach (var amount in new[] { 1u, 1000u, 12345u, uint.MaxValue })
{
    uint previousAmount = 0;
    for (var step = 0; step <= 100; step++)
    {
        var value = DamageTextMotion.CountAt(amount, step / 100f, 1f);
        Check(value >= previousAmount && value <= amount, "Count-up is monotonic and bounded");
        previousAmount = value;
    }
    Check(previousAmount == amount, "Count-up ends at exact observed amount");
}
Check(DamageTextMotion.CountAt(1000, 0.25f, 1f) < 100
    && DamageTextMotion.CountAt(1000, 0.75f, 1f) > 100, "Lower decimal places are revealed before higher ones");
var animatedHit = new DamageNumber(12345, ToucanTally.NumberFormat.Full, DamageNumberAnimation.CountUp, 0.4f);
Check(animatedHit.Frame(0f, 1.2f).Text == "0" && animatedHit.Frame(0.4f, 1.2f).Text == null
    && animatedHit.Frame(1f, 1.2f).Scale == 1f, "Count-up returns to original formatted text and scale");
Check(DamageTextMotion.CountDuration(0.8f, 0.5f) < 0.5f, "Short scroll lifetimes still settle before expiry");
var popHit = new DamageNumber(12345, ToucanTally.NumberFormat.Full, DamageNumberAnimation.ImpactPop, 0.4f);
Check(popHit.Frame(0f, 1.2f).Scale == 1f && popHit.Frame(0.1f, 1.2f).Scale > 1f
    && popHit.Frame(1f, 1.2f).Scale <= 1.12f && popHit.Frame(1f, 1.2f).Scale > 1f
    && popHit.Frame(0f, 1.2f).Text == null, "Impact pop grows slightly without changing true damage text");
Check(DamageTextMotion.DriftProgress(DamageNumberAnimation.ImpactPop, 0.8f) == 0f
    && DamageTextMotion.DriftProgress(DamageNumberAnimation.SingleBounce, 0.8f) == 0f
    && DamageTextMotion.DriftProgress(DamageNumberAnimation.CountUp, 0.8f) == 0.8f,
    "Impact and classic bounce stay anchored; count-up keeps the existing drift");
var classicBounceNumber = new DamageNumber(12345, ToucanTally.NumberFormat.Full, DamageNumberAnimation.SingleBounce, 0.4f);
Check(classicBounceNumber.VerticalOffset(0f, 1.0f) == 0f
    && classicBounceNumber.VerticalOffset(0.15f, 1.0f) < -0.8f
    && classicBounceNumber.VerticalOffset(0.30f, 1.0f) == 0f
    && classicBounceNumber.VerticalOffset(0.8f, 1.0f) == 0f
    && classicBounceNumber.Frame(0.15f, 1.0f).Text == null
    && classicBounceNumber.Frame(0.15f, 1.0f).Scale == 1f,
    "Classic bouncing numbers hop once, stay the same size, and return to the anchor");
Check(CombatStylePresets.Choices.Length == 3
    && CombatStylePresets.Choices.Select(p => p.FontId).Distinct().Count() == 3
    && CombatStylePresets.Choices.All(p => p.UsesGameFont || BundledFonts.DisplayName(p.FontId) != null)
    && CombatStylePresets.Choices.Any(p => p.FontId == BundledFonts.VI && p.Animation == DamageNumberAnimation.SingleBounce && p.Placement == DamageTextPlacement.FollowEnemy)
    && CombatStylePresets.Choices.Any(p => p.FontId == BundledFonts.XIII && p.Animation == DamageNumberAnimation.CountUp && p.Placement == DamageTextPlacement.FollowEnemy),
    "VI and XIII preserve their previous presets");
Check(CombatStylePresets.Choices.Count(p => p.UsesGameFont) == 1
    && CombatStylePresets.Choices.Any(p => p.Label.StartsWith("Final Fantasy XIV", StringComparison.Ordinal)
        && p.UsesGameFont && p.Placement == DamageTextPlacement.ScrollAreas
        && p.Animation == DamageNumberAnimation.Instant && !p.ThickOutline),
    "XIV restores the normal game font, thin outline, scroll areas and instant combat numbers");
// Floating anchors stabilize projected jitter independently of animation offsets.
var anchorFilter = new FloatingScreenAnchor();
var anchorStart = new System.Numerics.Vector2(320.25f, 190.25f);
Check(anchorFilter.Update(anchorStart, 1f / 60f) == anchorStart, "Floating text starts exactly at its projected anchor");
for (var sample = 0; sample < 120; sample++)
{
    var sign = sample % 2 == 0 ? 1f : -1f;
    var noisy = anchorStart + new System.Numerics.Vector2(sign * 0.90f, -sign * 0.60f);
    Check(anchorFilter.Update(noisy, 1f / 60f) == anchorStart, "Small projection noise does not shake floating text");
}
var smallMove = anchorStart + new System.Numerics.Vector2(4f, 0f);
var filteredMove = anchorFilter.Update(smallMove, 1f / 60f);
Check(filteredMove.X > anchorStart.X && filteredMove.X < smallMove.X && filteredMove.Y == anchorStart.Y,
    "Small actor movement is smoothed without overshoot");
var fastMove = anchorStart + new System.Numerics.Vector2(25f, 0f);
var fastFiltered = anchorFilter.Update(fastMove, 1f / 60f);
Check(fastMove.X - fastFiltered.X < 8f, "Fast camera/actor motion catches up quickly");
var cameraCut = anchorStart + new System.Numerics.Vector2(200f, -80f);
Check(anchorFilter.Update(cameraCut, 1f / 60f) == cameraCut, "Camera cuts do not drag floating text across the screen");
anchorFilter.Reset();
Check(anchorFilter.Update(anchorStart, 1f / 60f) == anchorStart, "Returning on-screen resets the filter");
Check(anchorFilter.Update(smallMove, 0.2f) == smallMove, "Long frame gaps snap directly to the new anchor");
var bounceAnchor = new FloatingScreenAnchor();
var bounce = new DamageNumber(1000, ToucanTally.NumberFormat.Full, DamageNumberAnimation.SingleBounce, 0.4f);
var bouncePeak = bounceAnchor.Update(anchorStart, 1f / 60f).Y + 36f * bounce.VerticalOffset(0.15f, 1.0f);
var bounceEnd = bounceAnchor.Update(anchorStart, 1f / 60f).Y + 36f * bounce.VerticalOffset(0.30f, 1.0f);
Check(bouncePeak < anchorStart.Y - 25f && bounceEnd == anchorStart.Y,
    "Anchor filtering never delays the intentional single bounce");
Check(DamageTextMotion.FreeSlot(0) == 0 && DamageTextMotion.FreeSlot(0b00000101) == 1
    && DamageTextMotion.FreeSlot(0xff) == -1, "Floating text uses a bounded independent slot pool");
Check(DamageTextMotion.Offset(0, 26, 1, 0) != DamageTextMotion.Offset(1, 26, 1, 0)
    && DamageTextMotion.Alpha(0) == 1f && DamageTextMotion.Alpha(1) == 0f,
    "Floating numbers fan out and expire");
 
// Hit scaling uses the displayed modifier independently of the animation or hit count.
int HitPercent(Modifier? modifier) => HitTextScale.ForModifier(modifier,
    HitTextScale.DefaultCritPercent, HitTextScale.DefaultDirectHitPercent, HitTextScale.DefaultCritDirectHitPercent);
Check(HitPercent(null) == 100 && HitPercent(Modifier.Blocked) == 100
    && HitPercent(Modifier.Parried) == 100 && HitPercent(Modifier.Resisted) == 100
    && HitPercent(Modifier.Overheal) == 100, "Normal and unrelated/disabled modifiers keep base size");
Check(HitPercent(Modifier.Crit) == 115 && HitPercent(Modifier.DirectHit) == 110
    && HitPercent(Modifier.CritDirectHit) == 125, "All three hit sizes have independent defaults");
Check(HitTextScale.ForModifier(Modifier.CritDirectHit, 180, 160, 110) == 110,
    "Critical direct hits use only their own multiplier");
Check(HitTextScale.ForModifier(Modifier.Crit, 100, 150, 150) == 100
    && HitTextScale.ForModifier(Modifier.Crit, -1, 150, 150) == 100
    && HitTextScale.ForModifier(Modifier.DirectHit, 125, int.MaxValue, 145) == 200,
    "100% restores original size and corrupt settings are bounded");
Check(MathF.Abs(HitTextScale.Resolve(null, 40f, HitPercent(Modifier.Crit)) - 46f) < 0.001f
    && MathF.Abs(HitTextScale.Resolve(20, 40f, HitPercent(Modifier.CritDirectHit)) - 25f) < 0.001f
    && HitTextScale.Resolve(null, 26f, 100) == 26f,
    "Scale applies after normal/sticky font or explicit event override is resolved");
// Text is emitted through separate ImGui AddText calls. Truncating their fractional
// origins independently can change the relative displacement while the fill moves.
var outlineVector = new System.Numerics.Vector2(2.6f, -2.6f);
var snappedOutline = TextPixelAlignment.Offset(outlineVector);
Check(snappedOutline == new System.Numerics.Vector2(3f, -3f)
    && TextPixelAlignment.Offset(-outlineVector) == -snappedOutline,
    "Pixel-aligned outline offsets are symmetric");
var oldDisplacements = new System.Collections.Generic.HashSet<float>();
System.Numerics.Vector2 ImGuiTextOrigin(System.Numerics.Vector2 point) =>
    new(MathF.Truncate(point.X), MathF.Truncate(point.Y));
for (var step = 0; step < 40; step++)
{
    var moving = new System.Numerics.Vector2(20.1f + step * 0.31f, 50.2f - step * 0.27f);
    var origin = TextPixelAlignment.Origin(moving);
    var run = TextPixelAlignment.Origin(new System.Numerics.Vector2(7.6f, -1.3f));
    oldDisplacements.Add((ImGuiTextOrigin(moving + outlineVector) - ImGuiTextOrigin(moving)).X);
    Check(ImGuiTextOrigin(origin + snappedOutline) - ImGuiTextOrigin(origin) == snappedOutline
        && ImGuiTextOrigin(origin + snappedOutline + run) - ImGuiTextOrigin(origin + run) == snappedOutline,
        "Moving main and fallback glyphs keep the same outline displacement");
    Check(MathF.Abs(origin.X - moving.X) <= 0.5f && MathF.Abs(origin.Y - moving.Y) <= 0.5f,
        "Pixel alignment moves the fill by at most half a pixel per axis");
}
Check(oldDisplacements.Count > 1, "Independent fractional text origins reproduce the old outline jitter");
var scaledCritHeight = HitTextScale.Resolve(null, 20f, HitPercent(Modifier.Crit));
Check(StaticSlotLayout.Find(new[] { new StaticSlot(24f, 20f) }, 100f, scaledCritHeight, 4f,
    false, true, 0, true, 24f, 20f, 24f) == 48f,
    "A larger crit cannot overlap the normal line in the static stack");

// Five equally sized slots start at 0, 24, 48, 72 and 96; up mirrors them.
foreach (var up in new[] { false, true })
{
    float Y(int slot) => up ? 96f - 24f * slot : 24f * slot;
    StaticSlot At(int slot) => new(Y(slot), 20f);
    float Find(StaticSlot[] occupied, int margin, int previous, bool enabled = true)
        => StaticSlotLayout.Find(occupied, 116f, 20f, 4f, up, enabled, margin, true, Y(previous), 20f);
    Check(Find(new[] { At(3) }, 2, 3) == Y(0), "First slot restarts beyond the requested distance");
    Check(Find(new[] { At(2) }, 2, 2) == Y(0), "Margin two restarts when nearest text is two slot steps away");
    Check(Find(new[] { At(1) }, 2, 1) == Y(2), "Margin two blocks restart when nearest text is one slot step away");
    Check(Find(new[] { At(1), At(4) }, 2, 4) == Y(2), "Fallback finds a later free slot without bypassing the first-slot margin");
    Check(float.IsNaN(Find(new[] { At(1), At(2), At(3), At(4) }, 2, 4)),
        "An otherwise free first slot is protected until the requested margin clears");
    Check(Find(new[] { At(1), At(2), At(3), At(4) }, 0, 4) == Y(0),
        "Margin zero permits reusing the first free slot");
    Check(Find(new[] { At(1), At(2), At(3), At(4) }, 2, 4, false) == Y(0),
        "Disabling the preference preserves cycling into any available slot");
    Check(Find(Array.Empty<StaticSlot>(), 20, 4) == Y(0), "An empty area can always start, even with an oversized margin");
    // Incoming two-line text is 40px, but the normal pitch is still 24px.
    var bigStart = up ? 76f : 0f;
    Check(StaticSlotLayout.Find(new[] { At(2) }, 116f, 40f, 4f, up, true, 2, true, Y(2), 20f, 24f) == bigStart,
        "Two-line text uses the stable normal slot margin rather than multiplying its own height");
    // A small blocker near the first row leaves a gap before a later line;
    // fallback must not refill the margin and keep the first row blocked indefinitely.
    Check(Find(new[] { At(1), At(4) }, 3, 4) == Y(3), "Fallback reserves the restart run even during steady traffic");
    Check(Find(new[] { At(3), At(4) }, 3, 3) == Y(0), "First slot reopens as soon as the blocker expires");
}
// Repeat the placement/release cycle with mixed normal and sticky heights.
foreach (var up in new[] { false, true })
foreach (var margin in new[] { 0, 2, 4 })
{
    var activeRows = new List<(StaticSlot Slot, int Expires)>();
    var lastY = 0f;
    var lastHeight = 20f;
    for (var frame = 0; frame < 200; frame++)
    {
        activeRows.RemoveAll(row => row.Expires <= frame);
        var occupied = activeRows.Select(row => row.Slot).ToArray();
        var incomingHeight = frame % 2 == 0 ? 20f : 36f;
        var y = StaticSlotLayout.Find(occupied, 216f, incomingHeight, 4f, up, true, margin,
            occupied.Length != 0, lastY, lastHeight, 24f);
        var edgeStart = up ? 216f - incomingHeight : 0f;
        var nearest = occupied.Length == 0 ? float.PositiveInfinity
            : occupied.Min(slot => up ? 216f - slot.Y - slot.Height : slot.Y);
        var canRestart = nearest + 0.01f >= MathF.Max(incomingHeight + 4f, margin * 24f);
        if (canRestart) Check(y == edgeStart, "Mixed-size stream immediately reuses an eligible first slot");
        if (float.IsNaN(y)) continue;
        Check(y >= 0f && y + incomingHeight <= 216f, "Mixed-size placement remains inside the area");
        Check(occupied.All(slot => y >= slot.Y + slot.Height + 4f - 0.01f ||
            slot.Y >= y + incomingHeight + 4f - 0.01f), "Mixed-size placement never overlaps another row");
        if (y == edgeStart) Check(canRestart, "Mixed-size first slot never bypasses the margin");
        activeRows.Add((new StaticSlot(y, incomingHeight), frame + 5 + frame % 7));
        lastY = y;
        lastHeight = incomingHeight;
    }
}
Check(CosmeticEffects.Entrance(EntranceEffect.None, 0) == (1f, 1f)
    && CosmeticEffects.Glow(TextGlowStyle.None, 0) == 0f, "Cosmetics off preserves original rendering");
foreach (var effect in Enum.GetValues<EntranceEffect>())
{
    for (var i = 0; i <= 100; i++)
    {
        var elapsed = i / 100f;
        var (scale, alpha) = CosmeticEffects.Entrance(effect, elapsed);
        Check(scale > 0f && scale <= CosmeticEffects.AtlasScale(effect) + 0.0001f && alpha >= 0f && alpha <= 1f,
            "Entrance envelope remains bounded by one stable font atlas");
    }
    Check(CosmeticEffects.Entrance(effect, 1f) == (1f, 1f), "Every entrance returns to rest size and opacity");
}
Check(CosmeticEffects.Glow(TextGlowStyle.Arrival, 0) > CosmeticEffects.Glow(TextGlowStyle.Arrival, 0.5f)
    && CosmeticEffects.Glow(TextGlowStyle.Arrival, 1.1f) == 0f, "Arrival glow decays without repeated pulses");
Check(CosmeticEffects.Glow(TextGlowStyle.Soft, 0, 0.5f) < CosmeticEffects.Glow(TextGlowStyle.Soft, 0, 2f)
    && CosmeticEffects.Glow(TextGlowStyle.Arrival, 0, 2f) <= 1f, "Glow strength is adjustable and bounded");
Check(CosmeticEffects.Entrance(EntranceEffect.FadeIn, 0.15f, 0.5f) == (1f, 1f),
    "Short-lived lines reach full opacity before their normal fade");
// Status artwork always fits its real texture aspect, and reserves only its actual width.
Check(StatusIconLayout.Size(24, 32, 32) == new System.Numerics.Vector2(24, 32),
    "Tall status icon keeps its native proportions without padding");
Check(StatusIconLayout.Size(48, 64, 32) == new System.Numerics.Vector2(24, 32),
    "High-resolution status art scales to the same proportions");
Check(StatusIconLayout.Size(40, 40, 32) == new System.Numerics.Vector2(32, 32),
    "Square status art stays square");
Check(StatusIconLayout.Size(32, 24, 32) == new System.Numerics.Vector2(32, 24),
    "Wide status icon fits without cropping");
var statusFrameAggregator = new Aggregator();
var statusFrameOutput = new List<CombatEvent>();
var statusFrameEvent = new CombatEvent { Category = EventCategory.BuffGain, Label = "+ Jog", IconId = 210101, IconIsStatus = true };
statusFrameAggregator.Add(statusFrameEvent, 0.5f, statusFrameOutput);
statusFrameAggregator.Add(statusFrameEvent, 0.5f, statusFrameOutput);
statusFrameAggregator.Tick(0.5f, statusFrameOutput);
Check(statusFrameOutput.Count == 1 && statusFrameOutput[0].IconIsStatus && statusFrameOutput[0].IconId == statusFrameEvent.IconId,
    "Merged notifications retain the original status icon and presentation provenance");
Check(AutoAttackIcons.Resolve(true, 1, 1, 0) == 61510u, "Player auto-attack uses In Duty icon");
Check(AutoAttackIcons.Resolve(true, 1, 1, 405) == 61510u, "Player auto-attack replaces placeholder icon");
Check(AutoAttackIcons.Resolve(true, 2, 1, 784) == 61534u, "Owned pet auto-attack uses Chocobo Porter icon");
Check(AutoAttackIcons.Resolve(false, 2, 1, 123) == 123u, "Named pet ability retains its icon");
Check(AutoAttackIcons.Resolve(false, 1, 1, 0) == 0u, "Ordinary damage keeps missing icon");
Check(AutoAttackIcons.Resolve(true, 0, 1, 0) == 61510u && AutoAttackIcons.Resolve(true, 2, 0, 0) == 61510u,
    "Unknown source or local actor is not classified as a pet for presentation");
var autoIconAggregator = new Aggregator();
var autoIconOutput = new List<CombatEvent>();
autoIconAggregator.Add(new CombatEvent { Category = EventCategory.OutgoingDamage, Label = "Attack", IsAutoAttack = true, SourceId = 1, IconId = AutoAttackIcons.Player, Amount = 10 }, 1f, autoIconOutput);
autoIconAggregator.Add(new CombatEvent { Category = EventCategory.OutgoingDamage, Label = "Attack", IsAutoAttack = true, SourceId = 2, IconId = AutoAttackIcons.Pet, Amount = 20 }, 1f, autoIconOutput);
autoIconAggregator.Add(new CombatEvent { Category = EventCategory.OutgoingDamage, Label = "Attack", IsAutoAttack = true, SourceId = 1, IconId = AutoAttackIcons.Player, Amount = 30 }, 1f, autoIconOutput);
autoIconAggregator.Tick(1f, autoIconOutput);
Check(autoIconOutput.Count == 2 && autoIconOutput.Exists(e => e.IconId == AutoAttackIcons.Player && e.Amount == 40 && e.Hits == 2 && e.SourceId == 1)
    && autoIconOutput.Exists(e => e.IconId == AutoAttackIcons.Pet && e.Amount == 20 && e.Hits == 1 && e.SourceId == 2),
    "Player and pet auto-attacks stay separate, same-icon impacts still merge and damage is conserved");
CaptureReport.Test();
RecordedValidation.Test();
CorrelationReplay.Test();
OverlayProfileScenarios.Test();
StructuredCaptureScenarios.Test();
PeriodicObservationReport.Test();
GroupedDotWindowScenarios.Test();
GroupedPeriodicScenarios.Test();
GroupedHotScenarios.Test();

var shieldHeal = new CombatEvent { Category = EventCategory.OutgoingHeal, SourceId = 1, TargetId = 2, ActionId = 3, ExecutionId = 4 };
var shieldGain = new CombatEvent { Category = EventCategory.OutgoingShield, SourceId = 1, TargetId = 2, ActionId = 3, ExecutionId = 4 };
Check(ShieldPairing.SameExecution(shieldHeal, shieldGain), "Same execution can pair");
var barrierExpectations = new ShieldPairingExpectations();
var ordinaryHeal = new CombatEvent { Category = EventCategory.OutgoingHeal, Label = "Lustrate", SourceId = 1, TargetId = 2, ActionId = 10, ExecutionId = 11, ExpectedHits = 1, Amount = 100 };
Check(!ShieldPairing.CanWait(ordinaryHeal, barrierExpectations.Contains(ordinaryHeal, 100), true),
    "Ordinary direct heals bypass the shield pairing window");
barrierExpectations.Observe(shieldHeal.ExecutionId, shieldHeal.SourceId, shieldHeal.TargetId, shieldHeal.ActionId, 100);
Check(barrierExpectations.Contains(shieldHeal, 3600) && ShieldPairing.CanWait(shieldHeal, true, true),
    "Heal waits for actual barrier evidence even when its gauge event precedes the heal");
Check(!barrierExpectations.Contains(ordinaryHeal, 100), "Distinct executions do not borrow barrier evidence");
Check(!barrierExpectations.Contains(new CombatEvent { Category = shieldHeal.Category, SourceId = shieldHeal.SourceId,
    TargetId = 88, ActionId = shieldHeal.ActionId, ExecutionId = shieldHeal.ExecutionId }, 100),
    "Distinct recipients do not borrow barrier evidence");
Check(!ShieldPairing.CanWait(shieldHeal, true, false), "Disabled or differently routed counterpart cannot delay the heal");
Check(ShieldPairing.CanWait(shieldGain, false, true), "Observed shield still waits for its heal");
Check(!ShieldPairing.CanWait(new CombatEvent { Category = EventCategory.OutgoingHeal, SourceId = 1, TargetId = 2, ActionId = 3, ExecutionId = 4, IsTick = true }, true, true), "HoTs never enter direct shield pairing");
Check(!ShieldPairing.CanWait(new CombatEvent { Category = EventCategory.OutgoingShield, SourceId = 1, TargetId = 2, ActionId = 3, ExecutionId = 4, PureShield = true }, true, true), "Standalone barriers do not wait for a heal");
Check(!barrierExpectations.Contains(shieldHeal, 10101), "Barrier expectation expires");
barrierExpectations.Clear();
Check(!barrierExpectations.Contains(shieldHeal, 200), "Zone clear removes barrier evidence");
var fastHealOutput = new List<CombatEvent>();
new Aggregator().Add(ordinaryHeal, 0.6f, fastHealOutput, automatic: true);
Check(fastHealOutput.Count == 1 && fastHealOutput[0] == ordinaryHeal, "A known single-hit heal needs neither a shield nor automatic merge wait");
var hiddenShieldHeal = new CombatEvent { Category = EventCategory.OutgoingHeal, Label = "Concitation", Amount = 100, Overheal = 100, ShieldAmount = 180, SourceId = 1, TargetId = 2, ActionId = 3, ExecutionId = 99, CombinedHealHits = 2 };
var shieldContribution = ShieldPairing.ShieldOnlyContribution(hiddenShieldHeal);
Check(shieldContribution.Amount == 0 && shieldContribution.Overheal == 0 && shieldContribution.ShieldAmount == 180 && ShieldPairing.SameExecution(hiddenShieldHeal, shieldContribution), "Hidden heal retains only shield and execution identity");
var shieldContributionAggregator = new Aggregator();
var shieldContributionOutput = new List<CombatEvent>();
shieldContributionAggregator.Add(shieldContribution, 0, shieldContributionOutput, true, combinedHealing: true);
shieldContributionAggregator.Add(new CombatEvent { Category = EventCategory.OutgoingHeal, Label = "Concitation", Amount = 200, ShieldAmount = 360, SourceId = 1, TargetId = 3, ActionId = 3, ExecutionId = 99, CombinedHealHits = 2 }, 0, shieldContributionOutput, true, combinedHealing: true);
Check(shieldContributionOutput.Count == 1 && shieldContributionOutput[0].Amount == 200 && shieldContributionOutput[0].ShieldAmount == 540, "Hidden heal shield merges with visible heal");
Check(!ShieldPairing.SameExecution(shieldHeal, new CombatEvent { Category = EventCategory.OutgoingShield, SourceId = 1, TargetId = 2, ActionId = 3, ExecutionId = 5 }), "Successive casts cannot pair");
Check(!ShieldPairing.SameExecution(shieldHeal, new CombatEvent { Category = EventCategory.OutgoingShield, SourceId = 1, TargetId = 2, ActionId = 3 }), "Unknown execution cannot pair");
Check(!ShieldPairing.SameExecution(shieldHeal, new CombatEvent { Category = EventCategory.OutgoingShield, SourceId = 1, TargetId = 8, ActionId = 3, ExecutionId = 4 }), "Distinct targets cannot pair");
long resetCalibrationNow = 100;
var resetCalibration = new PeriodicCalibration(() => resetCalibrationNow);
for (var sample = 0; sample < 3; sample++) resetCalibration.Observe(false, 1, 2, 3, 100);
Check(resetCalibration.Weight(false, 1, 2, 3) == 100, "Calibration established");
resetCalibration.Clear();
Check(resetCalibration.Weight(false, 1, 2, 3) == 0, "Zone transition drops calibration");
for (var sample = 0; sample < 3; sample++) resetCalibration.Observe(false, 1, 2, 3, 100);
resetCalibrationNow = 99;
Check(resetCalibration.Weight(false, 1, 2, 3) == 0, "Future calibration invalid");
resetCalibration.Observe(false, 1, 2, 3, 200);
Check(resetCalibration.Weight(false, 1, 2, 3) == 0, "Backward clock starts fresh calibration");

var heals = new HealMemory();
heals.Remember(1, 2, 10, 100, 20, true);
heals.Remember(3, 2, 11, 100, 0, false);
Check(!heals.TryTake(0, 2, 0, 100, out _), "Ambiguous unnamed heal must not match");
Check(heals.TryTake(1, 2, 10, 100, out var heal) && heal.Overheal == 20 && heal.FromPlayer, "Named heal must preserve attribution");
Check(heals.TryTake(0, 2, 0, 100, out heal) && heal.Action == 11, "Remaining unique heal must match");
Check(!heals.HasMatch(0, 2, 100), "Consumed heals must not remain");

long healNow = 100;
var timedHeals = new HealMemory(() => healNow);
timedHeals.Remember(1, 2, 10, 100, 20, true);
healNow++;
timedHeals.Remember(3, 2, 10, 100, 30, false);
healNow = 3100;
Check(timedHeals.HasMatch(1, 2, 100), "Heal age 3000 remains valid");
Check(!timedHeals.TryTake(0, 2, 0, 100, out _), "Ambiguous heal at boundary must not be consumed");
healNow++;
Check(!timedHeals.HasMatch(1, 2, 100), "Heal age 3001 expires");
Check(timedHeals.HasMatch(2, 2, 100), "Target source wildcard remains valid");
Check(!timedHeals.TryTake(0, 2, 99, 100, out _), "Named heal must not fall back");
Check(timedHeals.TryTake(2, 2, 0, 100, out heal) && heal.Action == 10 && heal.Overheal == 30 && !heal.FromPlayer, "Expiration resolves ambiguity and preserves attribution");
for (uint i = 1; i <= 65; i++)
    timedHeals.Remember(1, 2, 10, 100, i, true);
Check(!timedHeals.HasMatch(3, 2, 100) && !timedHeals.HasMatch(1, 3, 100) && !timedHeals.HasMatch(1, 2, 101), "Heal keys remain isolated");
for (uint i = 2; i <= 65; i++)
    Check(timedHeals.TryTake(1, 2, 10, 100, out heal) && heal.Overheal == i && heal.FromPlayer, "Heal capacity and named FIFO");
Check(!timedHeals.TryTake(1, 2, 10, 100, out heal) && heal == default, "Empty heal resets recall");
timedHeals.Remember(1, 2, 10, 100, 1, true);
healNow += 3001;
timedHeals.Remember(1, 2, 10, 100, 2, false);
Check(timedHeals.TryTake(1, 2, 0, 100, out heal) && heal.Overheal == 2, "Remember removes expired heal prefix");

var ticks = new TickMemory();
ticks.Remember(TickKind.Dot, 2, 100, 0, 0, (1, 2, 10, 0.25, null));
ticks.Remember(TickKind.Dot, 2, 100, 3, 11);
Check(!ticks.HasMatch(TickKind.Hot, 2, 100), "Tick kinds must remain separate");
Check(ticks.TryTake(TickKind.Dot, 2, 100, out var source, out var status, out var share)
    && source == 0 && status == 0 && share.HasValue && share.Value.Fraction == 0.25, "Unknown source and snapshot must survive");
Check(ticks.TryTake(TickKind.Dot, 2, 100, out source, out status) && source == 3 && status == 11, "Equal ticks must retain FIFO order");
Check(!ticks.HasMatch(TickKind.Dot, 2, 100), "Consumed ticks must not remain");

ticks.Remember(TickKind.Hot, 2, 100, 1, 10, missingHp: 40);
Check(ticks.TryTake(TickKind.Hot, 2, 100, out _, out _, out _, out var missingHp) && missingHp == 40, "Pre-tick missing HP must survive correlation");

// Named ownership and combined shares are snapshots, not fresh display-time observations.
var snapshotTicks = new TickMemory();
snapshotTicks.Remember(TickKind.Dot, 2, 100, 0, 42, namedOwner: PeriodicOwner.Yours);
snapshotTicks.Remember(TickKind.Dot, 2, 100, 0, 42, namedOwner: PeriodicOwner.Ambiguous);
snapshotTicks.Remember(TickKind.Hot, 2, 100, 0, 42, namedOwner: PeriodicOwner.NotYours);
snapshotTicks.Remember(TickKind.Dot, 2, 100, 0, 42);
Check(snapshotTicks.TryTake(TickKind.Dot, 2, 100, out _, out _, out _, out _, out var namedOwner)
    && namedOwner == PeriodicOwner.Yours, "Exclusive packet-time ownership survives correlation");
Check(snapshotTicks.TryTake(TickKind.Dot, 2, 100, out _, out _, out _, out _, out namedOwner)
    && namedOwner == PeriodicOwner.Ambiguous, "Ambiguous packet-time ownership survives FIFO");
Check(snapshotTicks.TryTake(TickKind.Hot, 2, 100, out _, out _, out _, out _, out namedOwner)
    && namedOwner == PeriodicOwner.NotYours, "Foreign packet-time ownership is not missing evidence");
Check(snapshotTicks.TryTake(TickKind.Dot, 2, 100, out _, out _, out _, out _, out namedOwner)
    && namedOwner == null, "Unavailable ownership stays unknown");
Check(!snapshotTicks.TryTake(TickKind.Dot, 2, 100, out _, out _, out _, out _, out namedOwner)
    && namedOwner == null, "Unmatched tick resets named ownership");
snapshotTicks.Remember(TickKind.Dot, 2, 100, 0, share: (0, 0, 0, 0, null));
snapshotTicks.Remember(TickKind.Dot, 2, 100, 0);
Check(snapshotTicks.TryTake(TickKind.Dot, 2, 100, out _, out _, out var snapshotShare)
    && snapshotShare.HasValue && snapshotShare.Value.Total == 0, "Observed empty status list remains distinct from missing snapshot");
Check(snapshotTicks.TryTake(TickKind.Dot, 2, 100, out _, out _, out snapshotShare)
    && !snapshotShare.HasValue, "Unavailable combined snapshot permits fallback");

// Source ownership is captured before a summon disappears or its ID is reused.
snapshotTicks.Remember(TickKind.Dot, 2, 100, 9, 42, sourceOwner: PeriodicOwner.Yours);
snapshotTicks.Remember(TickKind.Dot, 2, 100, 9, 42, sourceOwner: PeriodicOwner.NotYours);
snapshotTicks.Remember(TickKind.Hot, 2, 100, 9, 42);
Check(snapshotTicks.TryTake(TickKind.Dot, 2, 100, out _, out _, out _, out _, out _, out var packetOwner)
    && packetOwner == PeriodicOwner.Yours, "Owned summon source survives until display");
Check(snapshotTicks.TryTake(TickKind.Dot, 2, 100, out _, out _, out _, out _, out _, out packetOwner)
    && packetOwner == PeriodicOwner.NotYours, "Foreign source snapshot survives ID reuse");
Check(snapshotTicks.TryTake(TickKind.Hot, 2, 100, out _, out _, out _, out _, out _, out packetOwner)
    && packetOwner == null, "Unknown source permits live fallback");
Check(!snapshotTicks.TryTake(TickKind.Hot, 2, 100, out _, out _, out _, out _, out _, out packetOwner)
    && packetOwner == null, "Unmatched tick resets source ownership");
snapshotTicks.Remember(TickKind.Hot, 2, 100, 9, 42, sourceOwner: PeriodicOwner.Yours);
Check(snapshotTicks.TryTake(TickKind.Hot, 2, 100, out _, out _, out _, out _, out _, out packetOwner)
    && packetOwner == PeriodicOwner.Yours, "Delayed HoT ownership also survives");

// Deterministic expiration boundaries and FIFO attribution after prefix removal.
long tickNow = 100;
var timedTicks = new TickMemory(() => tickNow);
timedTicks.Remember(TickKind.Dot, 2, 100, 1, 10);
tickNow = 101;
var ownedStatuses = new uint[] { 11, 12 };
timedTicks.Remember(TickKind.Dot, 2, 100, 3, 11, (1, 2, 11, 0.5, ownedStatuses), 40);
timedTicks.Remember(TickKind.Hot, 2, 100, 4);
timedTicks.Remember(TickKind.Dot, 2, 100, 5, 12);
tickNow = 3100;
Check(timedTicks.HasMatch(TickKind.Dot, 2, 100), "Age 3000 remains valid");
tickNow = 3101;
Check(timedTicks.HasMatch(TickKind.Dot, 2, 100) && timedTicks.HasMatch(TickKind.Dot, 2, 100), "HasMatch must not consume live ticks");
Check(timedTicks.TryTake(TickKind.Dot, 2, 100, out source, out status, out share, out missingHp)
    && source == 3 && status == 11 && missingHp == 40 && share.HasValue
    && share.Value.Own == 1 && share.Value.Total == 2 && share.Value.Status == 11
    && share.Value.Fraction == 0.5 && ReferenceEquals(share.Value.OwnedStatuses, ownedStatuses), "Expired prefix must not steal attribution");
Check(timedTicks.TryTake(TickKind.Dot, 2, 100, out source) && source == 5, "FIFO survives interleaved kinds");
tickNow = 3102;
Check(!timedTicks.TryTake(TickKind.Hot, 2, 100, out source, out status, out share, out missingHp)
    && source == 0 && status == 0 && share == null && missingHp == null, "Expired take resets outputs");
timedTicks.Remember(TickKind.Dot, 2, 100, 1);
tickNow += 3001;
timedTicks.Remember(TickKind.Dot, 2, 100, 2);
Check(timedTicks.TryTake(TickKind.Dot, 2, 100, out source) && source == 2, "Remember removes expired prefix");
for (uint i = 1; i <= 129; i++)
    timedTicks.Remember(TickKind.Dot, 2, 100, i);
Check(!timedTicks.HasMatch(TickKind.Dot, 3, 100) && !timedTicks.HasMatch(TickKind.Dot, 2, 101), "Target and amount must match");
for (uint i = 2; i <= 129; i++)
    Check(timedTicks.TryTake(TickKind.Dot, 2, 100, out source) && source == i, "Capacity eviction preserves FIFO");
Check(!timedTicks.HasMatch(TickKind.Dot, 2, 100), "Capacity retains exactly 128 entries");

var calibration = new PeriodicCalibration();
calibration.Observe(false, 1, 2, 10, 100);
calibration.Observe(false, 1, 2, 10, 200);
Check(calibration.Weight(false, 1, 2, 10) == 0, "Insufficient samples must not be used");
calibration.Observe(false, 1, 2, 10, 300);
Check(calibration.Weight(false, 1, 2, 10) == 200, "Three samples must yield mean");
Check(calibration.Weight(true, 1, 2, 10) == 0 && calibration.Weight(false, 3, 2, 10) == 0
    && calibration.Weight(false, 1, 3, 10) == 0 && calibration.Weight(false, 1, 2, 11) == 0, "Calibration keys must remain isolated");
long calibrationNow = 100;
var timedCalibration = new PeriodicCalibration(() => calibrationNow);
for (var i = 0; i < 8; i++) timedCalibration.Observe(false, 1, 2, 10, 100);
timedCalibration.Observe(false, 1, 2, 10, 180);
Check(timedCalibration.Weight(false, 1, 2, 10) == 110, "Calibration count caps at eight");
calibrationNow += 300000;
Check(timedCalibration.Weight(false, 1, 2, 10) == 110, "Calibration age 300000 remains valid");
calibrationNow++;
Check(timedCalibration.Weight(false, 1, 2, 10) == 0, "Calibration age 300001 expires");
timedCalibration.Observe(false, 1, 2, 10, 200);
timedCalibration.Observe(false, 1, 2, 10, 200);
Check(timedCalibration.Weight(false, 1, 2, 10) == 0, "Expired calibration resets sample count");
timedCalibration.Observe(false, 1, 2, 10, 200);
Check(timedCalibration.Weight(false, 1, 2, 10) == 200, "Expired calibration resets mean");
var capacityCalibration = new PeriodicCalibration(() => calibrationNow);
for (uint i = 1; i <= 1025; i++)
{
    calibrationNow++;
    for (var j = 0; j < 3; j++) capacityCalibration.Observe(false, 1, 2, i, 100);
}
Check(capacityCalibration.Weight(false, 1, 2, 1) == 0 &&
    capacityCalibration.Weight(false, 1, 2, 2) == 100 &&
    capacityCalibration.Weight(false, 1, 2, 1025) == 100, "Calibration evicts oldest at capacity");

HealingBudget? lazyBudget = null;
Check(HealingBudget.ApplyLazy(ref lazyBudget, 1, 500, 1000, 300) == 0 && lazyBudget != null, "First tracked heal initializes packet budget");
var originalBudget = lazyBudget;
Check(HealingBudget.ApplyLazy(ref lazyBudget, 1, 500, 1000, 300) == 100 && ReferenceEquals(originalBudget, lazyBudget), "Lazy budget preserves cumulative overheal");
Check(HealingBudget.ApplyLazy(ref lazyBudget, 2, 500, 1000, 300) == 0, "Lazy budget isolates targets");
lazyBudget = null;
Check(HealingBudget.ApplyLazy(ref lazyBudget, 1, 500, 1000, 0) == 0, "Zero heal initializes lazy budget");
Check(HealingBudget.ApplyLazy(ref lazyBudget, 1, 0, 1000, 600) == 100, "New packet budget preserves initial HP even after zero heal");

var budget = new HealingBudget();
Check(budget.Apply(1, 500, 1000, 300) == 0, "First heal fits missing HP");
Check(budget.Apply(1, 500, 1000, 300) == 100, "Second heal shares remaining HP");
Check(budget.Apply(1, 500, 1000, 50) == 50, "Further heal is fully overheal");
Check(budget.Apply(2, 500, 1000, 300) == 0, "Targets have independent budgets");
Check(budget.Apply(3, 1000, 1000, 50) == 50, "Full HP is entirely overheal");
Check(budget.Apply(3, 0, 1000, 50) == 50, "Later HP readings must not reset a budget");
Check(budget.Apply(4, 1200, 1000, 50) == 50, "Current HP above maximum must not underflow");
Check(budget.Apply(5, 500, 1000, 0) == 0, "Zero heal preserves initial budget");
Check(budget.Apply(5, 0, 1000, 600) == 100, "Zero heal initializes target budget");
Check(budget.Apply(6, 0, uint.MaxValue, uint.MaxValue) == 0, "Maximum unsigned heal fits budget");
Check(budget.Apply(6, 0, uint.MaxValue, 1) == 1, "Exhausted unsigned budget stays zero");
Check(BarrierDescription.Matches("A barrier absorbing damage."), "Absorbing barrier must match");
Check(BarrierDescription.Matches("Nullifies damage up to a specified amount."), "Limited absorption must match");
Check(!BarrierDescription.Matches("Damage taken is reduced by 10%."), "Mitigation alone is not a barrier");
Check(!BarrierDescription.Matches("Restoring HP over time."), "Regen is not a barrier");
Check(!BarrierDescription.Matches(""), "Unknown descriptions must not match");
var ownership = new OwnershipMemory();
ownership.Remember(10, 1, 100);
Check(ownership.WasOwned(10, 1, 200), "Recently observed pet retains owner");
Check(!ownership.WasOwned(10, 2, 200), "Different owner must not match");
Check(!ownership.WasOwned(10, 1, 5101), "Ownership expires");
ownership.Remember(10, 1, 6000);
ownership.Forget(10);
Check(!ownership.WasOwned(10, 1, 6001), "Reused entity invalidates ownership");
var aggregator = new Aggregator();
var output = new System.Collections.Generic.List<CombatEvent>();
CombatEvent Hit(long id, uint amount) => new() { Category = EventCategory.OutgoingDamage, Label = "Test", ExecutionId = id, ExpectedHits = 2, Amount = amount };
aggregator.Add(Hit(1, 100), 0, output, true);
aggregator.Add(Hit(2, 200), 0, output, true);
Check(output.Count == 0, "Separate casts must wait independently");
aggregator.Add(Hit(1, 300), 0, output, true);
Check(output.Count == 1 && output[0].Amount == 400 && output[0].Hits == 2, "First execution merges independently");
aggregator.Tick(2f, output);
Check(output.Count == 2 && output[1].Amount == 200, "Incomplete execution flushes on timeout");
output.Clear();
aggregator.Add(Hit(3, 10), 1f, output);
aggregator.Add(Hit(4, 20), 1f, output);
aggregator.Tick(0.5f, output);
Check(output.Count == 0, "Manual aggregation waits for its window");
aggregator.Tick(0.5f, output);
Check(output.Count == 1 && output[0].Amount == 30 && output[0].Hits == 2 &&
    output[0].ExecutionId == 0, "Manual aggregation merges mixed executions");
aggregator.Tick(1f, output);
Check(output.Count == 1, "Expired batch flushes only once");
output.Clear();
aggregator.Add(Hit(5, 50), 0, output, true);
aggregator.Add(Hit(6, 60), 0, output, true);
aggregator.Tick(2f, output);
Check(output.Count == 2 &&
    ((output[0].ExecutionId == 5 && output[0].Amount == 50 && output[1].ExecutionId == 6 && output[1].Amount == 60) ||
     (output[0].ExecutionId == 6 && output[0].Amount == 60 && output[1].ExecutionId == 5 && output[1].Amount == 50)),
    "Simultaneous expiration flushes both independent executions with correct amounts");
output.Clear();
aggregator.Add(Hit(7, 70), 1f, output);
aggregator.Clear();
aggregator.Tick(2f, output);
Check(output.Count == 0, "Clear discards pending batches");
aggregator.Add(Hit(8, 80), 0, output);
Check(output.Count == 1 && output[0].Amount == 80, "Zero window bypasses aggregation");

// Filtered impacts finish an automatic execution without altering its visible total or hit count.
output.Clear();
aggregator.Clear();
aggregator.Add(Hit(9, 10), 0, output, automatic: true, visible: false);
Check(output.Count == 0, "A hidden first impact must not be displayed");
aggregator.Add(Hit(9, 200), 0, output, true);
Check(output.Count == 1 && output[0].Amount == 200 && output[0].Hits == 1, "Hidden first impact completes only the visible hit");
output.Clear();
aggregator.Add(Hit(10, 300), 0, output, true);
aggregator.Add(Hit(10, 500), 0, output, automatic: true, visible: false);
Check(output.Count == 1 && output[0].Amount == 300 && output[0].Hits == 1, "Hidden last impact releases an incomplete-looking cast");
output.Clear();
aggregator.Add(Hit(11, 100), 0, output, automatic: true, visible: false);
aggregator.Add(Hit(11, 200), 0, output, automatic: true, visible: false);
aggregator.Add(Hit(12, 100), 0, output, automatic: true, visible: false);
aggregator.Tick(2f, output);
Check(output.Count == 0, "Fully hidden executions and hidden-only timeouts never display");
aggregator.Add(Hit(13, 100), 1f, output, visible: false);
aggregator.Add(Hit(14, 200), 1f, output);
aggregator.Tick(1f, output);
Check(output.Count == 1 && output[0].Amount == 200 && output[0].Hits == 1, "Hidden manual impact contributes nothing");
output.Clear();
aggregator.Add(new CombatEvent { Category = EventCategory.OutgoingHeal, Label = "Same", IsTick = true, Amount = 100 }, 1f, output);
aggregator.Add(new CombatEvent { Category = EventCategory.OutgoingHeal, Label = "Same", Amount = 200 }, 1f, output);
aggregator.Tick(1f, output);
Check(output.Count == 2, "Periodic and direct healing do not share a manual batch");
output.Clear();
aggregator.Add(new CombatEvent { Category = EventCategory.OutgoingDamage, Label = "Same", Name = "A", Amount = 100 }, 1f, output);
aggregator.Add(new CombatEvent { Category = EventCategory.OutgoingDamage, Label = "Same", Name = "B", Amount = 200 }, 1f, output);
aggregator.Tick(1f, output);
Check(output.Count == 2, "Different filter names do not share a manual batch");
output.Clear();

// Automatic direct-healing routing: neither a single confirmed hit nor an
// uncorrelated direct heal enters a guessed time-based batch. Both directions
// share the exact same policy; manual merge and explicit throttling remain available.
foreach (var category in new[] { EventCategory.OutgoingHeal, EventCategory.IncomingHeal })
{
    CombatEvent HealImpact(long execution, int expected, uint amount, bool tick = false) => new()
    {
        Category = category, Label = "Heal", ExecutionId = execution, ExpectedHits = expected, Amount = amount, IsTick = tick,
    };
    var single = HealImpact(800, 1, 100);
    var unknown = HealImpact(0, 0, 200);
    var multiple = HealImpact(801, 3, 100);
    var hot = HealImpact(0, 0, 100, true);
    Check(!Aggregator.HasMultipleDirectHealImpacts(single) && !Aggregator.HasMultipleDirectHealImpacts(unknown)
        && Aggregator.HasMultipleDirectHealImpacts(multiple) && !Aggregator.HasMultipleDirectHealImpacts(hot),
        "Only confirmed multi-impact direct heals use automatic batching");
    var timing = new Aggregator();
    var healed = new List<CombatEvent>();
    void RouteHeal(CombatEvent e) => timing.Add(e, Aggregator.HealWindow(e, 0, 0.6f, true, true), healed,
        automatic: Aggregator.HasMultipleDirectHealImpacts(e));
    RouteHeal(single);
    RouteHeal(unknown);
    Check(healed.Count == 2 && healed[0] == single && healed[1] == unknown && timing.PendingCount == 0,
        "Single and uncorrelated direct healing is immediate in both directions");
    Check(Aggregator.HealWindow(single, 0.25f, 0.6f, true, true) == 0.25f &&
        Aggregator.HealWindow(single, 0, 0.6f, true, false) == 0.6f &&
        Aggregator.HealWindow(hot, 0, 0.6f, true, true) == 0.6f,
        "Explicit throttle, manual healing and HoT windows retain their behavior");
    healed.Clear();
    RouteHeal(multiple);
    timing.Tick(1.5f, healed);
    RouteHeal(HealImpact(801, 3, 200));
    timing.Tick(1.5f, healed);
    Check(healed.Count == 0, "A confirmed staggered heal waits only for its remaining impacts");
    RouteHeal(HealImpact(801, 3, 300));
    Check(healed.Count == 1 && healed[0].Amount == 600 && healed[0].Hits == 3 && timing.PendingCount == 0,
        "Confirmed staggered heal releases immediately on completion");
    healed.Clear();
    RouteHeal(HealImpact(802, 2, 100));
    timing.Tick(2f, healed);
    Check(healed.Count == 1 && healed[0].Amount == 100, "Missing heal impact releases at the idle deadline");
}

// Staggered known impacts renew an idle window without changing manual aggregation.
output.Clear();
aggregator.Clear();
CombatEvent Staggered(long id, uint amount, int expected = 3) => new()
{
    Category = EventCategory.OutgoingDamage, Label = "Staggered", ExecutionId = id,
    ExpectedHits = expected, Amount = amount,
};
aggregator.Add(Staggered(101, 100), 0, output, true);
aggregator.Tick(1.5f, output);
aggregator.Add(Staggered(101, 200), 0, output, true);
aggregator.Tick(1.5f, output);
Check(output.Count == 0, "Known staggered execution stays open while new impacts arrive");
aggregator.Add(Staggered(101, 300), 0, output, true);
Check(output.Count == 1 && output[0].Amount == 600 && output[0].Hits == 3, "Staggered execution completes as one batch");
output.Clear();
aggregator.Add(Staggered(102, 10, 5), 0, output, true);
aggregator.Tick(1.5f, output);
aggregator.Add(Staggered(102, 20, 5), 0, output, true);
aggregator.Tick(1.5f, output);
aggregator.Add(Staggered(102, 30, 5), 0, output, true);
aggregator.Tick(1.5f, output);
aggregator.Add(Staggered(102, 40, 5), 0, output, true);
aggregator.Tick(0.5f, output);
Check(output.Count == 1 && output[0].Amount == 100 && output[0].Hits == 4, "Automatic absolute timeout remains bounded at five seconds");
output.Clear();
aggregator.Add(Staggered(103, 100), 0, output, true);
aggregator.Tick(1.5f, output);
aggregator.Add(Staggered(104, 100), 0, output, true);
aggregator.Tick(0.5f, output);
Check(output.Count == 1 && output[0].ExecutionId == 103, "Another execution cannot renew the first execution's idle timer");
aggregator.Tick(1.5f, output);
Check(output.Count == 2 && output[1].ExecutionId == 104, "Separate delayed execution times out independently");
output.Clear();
aggregator.Add(Staggered(105, 100), 1f, output);
aggregator.Tick(0.75f, output);
aggregator.Add(Staggered(106, 200), 1f, output);
aggregator.Tick(0.25f, output);
Check(output.Count == 1 && output[0].Amount == 300, "Manual window remains measured from first hit");
output.Clear();
aggregator.Add(Staggered(107, 100), 0, output, true);
aggregator.Tick(1.5f, output);
aggregator.Add(Staggered(107, 200), 0, output, automatic: true, visible: false);
aggregator.Tick(1f, output);
Check(output.Count == 0, "Filtered observed impact renews the known execution idle window");
aggregator.Add(Staggered(107, 300), 0, output, true);
Check(output.Count == 1 && output[0].Amount == 400 && output[0].Hits == 2, "Delayed filtered impact completes without changing totals");
output.Clear();

long castNow = 100;
var timedCasts = new CastMemory(() => castNow);
timedCasts.Remember(1, 1, 2, 3, 100, false, 2);
castNow = 101;
timedCasts.Remember(2, 1, 2, 3, 100, false, 3);
timedCasts.Remember(3, 1, 2, 3, 100, true, 4);
castNow = 5100;
Check(timedCasts.Take(1, 2, 3, 100, false) == (1L, 2), "Cast age 5000 remains valid");
Check(timedCasts.Take(2, 2, 3, 100, false) == default &&
    timedCasts.Take(1, 3, 3, 100, false) == default &&
    timedCasts.Take(1, 2, 4, 100, false) == default &&
    timedCasts.Take(1, 2, 3, 101, false) == default, "Cast keys remain isolated");
castNow = 5102;
Check(timedCasts.Take(1, 2, 3, 100, false) == default &&
    timedCasts.Take(1, 2, 3, 100, true) == default, "Cast age 5001 expires");
for (var i = 1; i <= 2049; i++)
    timedCasts.Remember(i, 1, 2, 3, 100, false, i);
for (var i = 2; i <= 2049; i++)
    Check(timedCasts.Take(1, 2, 3, 100, false) == ((long)i, i), "Cast capacity preserves FIFO and hit count");
Check(timedCasts.Take(1, 2, 3, 100, false) == default, "Cast memory is empty after consumption");

var missingCasts = new CastMemory();
missingCasts.Remember(1, 9, 2, 3, 100, false, 2, true);
Check(missingCasts.TakeMissingSource(2, 3, 100, false) == (1L, 2, 9u, true), "Unique named owned impact recovers missing source");
Check(missingCasts.Take(9, 2, 3, 100, false) == default, "Recovered impact is consumed exactly once");
missingCasts.Remember(2, 9, 2, 3, 100, false, 2, true);
missingCasts.Remember(3, 8, 2, 3, 100, false, 0, false);
Check(missingCasts.TakeMissingSource(2, 3, 100, false) == default, "Foreign competitor prevents source inference");
Check(missingCasts.Take(8, 2, 3, 100, false).Id == 3, "Ambiguous candidate remains available for exact match");
Check(missingCasts.TakeMissingSource(2, 3, 100, false) == default, "Earlier ambiguity cannot turn into false uniqueness");
Check(missingCasts.Take(9, 2, 3, 100, false).Id == 2, "Owned exact match survives ambiguity");
missingCasts.Remember(4, 8, 2, 3, 100, true, 1, false);
Check(missingCasts.TakeMissingSource(2, 3, 100, false) == default, "Missing source lookup isolates heal and damage");
Check(missingCasts.TakeMissingSource(2, 3, 100, true) == (4L, 1, 8u, false), "Unique foreign heal retains foreign ownership");
missingCasts.Remember(5, 0, 2, 3, 100, false, 1, false);
Check(missingCasts.TakeMissingSource(2, 3, 100, false) == default, "Zero packet source is not proof of ownership");
missingCasts.Remember(6, 9, 2, 3, 100, false, 2, true);
Check(missingCasts.TakeMissingSource(2, 3, 100, false) == default, "Unknown packet source also blocks inference");
long recoveryNow = 100;
var overflowCasts = new CastMemory(() => recoveryNow);
for (var i = 1; i <= 2049; i++) overflowCasts.Remember(i, 9, 2, (uint)i, 100, false, 1, true);
Check(overflowCasts.TakeMissingSource(2, 2049, 100, false) == default, "Eviction disables inference while an evicted competitor may still be live");
recoveryNow = 5101;
overflowCasts.Remember(2050, 9, 2, 3, 100, false, 1, true);
Check(overflowCasts.TakeMissingSource(2, 3, 100, false).Id == 2050, "Inference resumes after the eviction window");
var exactHeals = new HealMemory();
exactHeals.Remember(3, 2, 10, 100, 25, false);
exactHeals.Remember(2, 2, 10, 100, 10, true);
Check(exactHeals.TryTake(2, 2, 10, 100, out var exactHeal, exactSource: true)
    && exactHeal.Overheal == 10 && exactHeal.FromPlayer, "Recovered self-source heal does not wildcard-match another caster");

Check(CasterOwnership.IsOwnedCompanion(true, true, 1, 1), "Owned battle NPC pet or buddy is recognized");
Check(!CasterOwnership.IsOwnedCompanion(false, true, 1, 1), "Non-battle object subkind cannot confer pet ownership");
Check(!CasterOwnership.IsOwnedCompanion(true, false, 1, 1), "Unknown battle NPC subtype is not assumed to be a summon");
Check(!CasterOwnership.IsOwnedCompanion(true, true, 2, 1), "Foreign companion is not yours");
Check(!CasterOwnership.IsOwnedCompanion(true, true, 0, 0), "No local player cannot establish ownership");
var zoneOwners = new OwnershipMemory();
zoneOwners.Remember(9, 1, 100);
zoneOwners.Clear();
Check(!zoneOwners.WasOwned(9, 1, 101), "Old zone ownership is cleared");
var zoneCasts = new CastMemory();
var beforeZone = zoneCasts.NextId();
zoneCasts.Remember(beforeZone, 9, 2, 3, 100, false, 1, true);
zoneCasts.Clear();
Check(zoneCasts.TakeMissingSource(2, 3, 100, false) == default && zoneCasts.Take(9, 2, 3, 100, false) == default,
    "Old zone impact candidates are cleared");
Check(zoneCasts.NextId() > beforeZone, "Execution IDs remain monotonic across zones");
var zoneTicks = new TickMemory();
zoneTicks.Remember(TickKind.Dot, 2, 100, 9, 42, sourceOwner: PeriodicOwner.Yours);
zoneTicks.Clear();
Check(!zoneTicks.HasMatch(TickKind.Dot, 2, 100), "Old zone periodic candidates are cleared");
var zoneHeals = new HealMemory();
zoneHeals.Remember(9, 2, 3, 100, 0, true);
zoneHeals.Clear();
Check(!zoneHeals.HasMatch(9, 2, 100), "Old zone heal candidates are cleared");

var indirectCasts = new CastMemory();
indirectCasts.Remember(1, 9, 2, 3, 100, false, 2, true);
Check(indirectCasts.TakeIndirectDamage(2, 3, 100) == (1L, 2, 9u, true), "Unique named indirect damage recovers caster");
Check(indirectCasts.TakeIndirectDamage(2, 3, 100) == default, "Recovered indirect candidate is consumed");
indirectCasts.Remember(2, 9, 2, 3, 100, false, 2, true);
indirectCasts.Remember(3, 2, 2, 3, 100, false, 0, false);
Check(indirectCasts.TakeIndirectDamage(2, 3, 100) == (3L, 0, 2u, false), "Exact self-damage takes priority over inference");
Check(indirectCasts.Take(9, 2, 3, 100, false).Id == 2, "Self-damage does not consume unrelated owned packet");
indirectCasts.Remember(4, 9, 2, 3, 100, false, 1, true);
indirectCasts.Remember(5, 8, 2, 3, 100, false, 0, false);
Check(indirectCasts.TakeIndirectDamage(2, 3, 100) == default, "Competing foreign damage prevents indirect attribution");
indirectCasts.Clear();
indirectCasts.Remember(6, 8, 2, 3, 100, false, 0, false);
Check(indirectCasts.TakeIndirectDamage(2, 3, 100) == (6L, 0, 8u, false), "Unique foreign indirect hit stays foreign");
indirectCasts.Remember(7, 9, 2, 3, 100, true, 1, true);
Check(indirectCasts.TakeIndirectDamage(2, 3, 100) == default, "Indirect damage does not consume healing");

Span<uint> packetTargets = stackalloc uint[33];
var packetTargetCount = 0;
Check(PacketTargets.TryRecord(packetTargets, ref packetTargetCount, 2), "First killing notification for a target is allowed");
Check(!PacketTargets.TryRecord(packetTargets, ref packetTargetCount, 2), "Repeated lethal effects on one target do not duplicate the notification");
Check(PacketTargets.TryRecord(packetTargets, ref packetTargetCount, 3), "Different recipients get independent notifications");
Check(!PacketTargets.TryRecord(packetTargets, ref packetTargetCount, 0), "Unknown recipient cannot be recorded");
for (uint target = 4; target <= 34; target++)
    Check(PacketTargets.TryRecord(packetTargets, ref packetTargetCount, target), "All packet recipients including caster fit");
Check(packetTargetCount == 33 && !PacketTargets.TryRecord(packetTargets, ref packetTargetCount, 35), "Full packet target buffer stays bounded");
packetTargetCount = 0;
Check(PacketTargets.TryRecord(packetTargets, ref packetTargetCount, 2), "New packet does not inherit notification suppression");

var casts = new CastMemory();
var first = casts.NextId();
var second = casts.NextId();
casts.Remember(first, 1, 2, 3, 100, false, 2);
casts.Remember(second, 1, 2, 3, 100, false, 1);
Check(casts.Take(1, 2, 3, 100, true).Id == 0, "Heal must not consume damage");
Check(casts.Take(1, 2, 3, 100, false).Id == first, "Identical hits match FIFO");
Check(casts.Take(1, 2, 3, 100, false).Id == second, "Second execution remains independent");
output.Clear();
aggregator.Clear();
CombatEvent Shield(uint target) => new() { Category = EventCategory.OutgoingShield, Label = "Barrier", SourceId = 1, TargetId = target, ActionId = 3, ExecutionId = 4, ExpectedHits = 2, PureShield = true, ShieldAmount = 100 };
aggregator.Add(Shield(2), 0, output, true);
aggregator.Add(Shield(5), 0, output, true);
Check(output.Count == 1 && output[0].SourceId == 1 && output[0].TargetId == 0 && output[0].ActionId == 3 && output[0].ExecutionId == 4, "Merged metadata retains only common identifiers");
Check(output[0].PureShield && output[0].ShieldAmount == 200, "Pure shield aggregation preserves type and amount");


// Owned self/party AoE presentation: actual packet counts remain directional.
var combinedCasts = new CastMemory(() => 1000);
combinedCasts.Remember(700, 1, 1, 3583, 5579, true, 1, true, 8);
combinedCasts.Remember(700, 1, 2, 3583, 5673, true, 7, true, 8);
combinedCasts.Remember(701, 3, 1, 3583, 100, true, 1, false, 8);
var selfMatch = combinedCasts.Take(1, 1, 3583, 5579, true, out var selfCombinedHits);
var otherMatch = combinedCasts.TakeMissingSource(2, 3583, 5673, true, out var otherCombinedHits);
combinedCasts.Take(3, 1, 3583, 100, true, out var foreignCombinedHits);
Check(selfMatch.Count == 1 && otherMatch.Count == 7 && selfCombinedHits == 8
    && otherCombinedHits == 8 && foreignCombinedHits == 0, "Combined count survives exact/recovered owned matches only");
CombatEvent CombinedHeal(long execution, bool self, uint amount, uint over = 0, uint shield = 0, int combined = 3)
    => new() { Category = self ? EventCategory.IncomingHeal : EventCategory.OutgoingHeal,
        Label = "AoE heal", SourceId = 1, TargetId = self ? 1u : amount, ActionId = 3583,
        ExecutionId = execution, ExpectedHits = self ? 1 : 2, CombinedHealHits = combined,
        Amount = amount, Overheal = over, ShieldAmount = shield };
foreach (var selfFirst in new[] { true, false })
{
    output.Clear(); aggregator.Clear();
    var selfHeal = CombinedHeal(702, true, 100, 10, 25);
    var partyA = CombinedHeal(702, false, 200, 30, 50);
    var partyB = CombinedHeal(702, false, 300, 20, 75);
    var sequence = selfFirst ? new[] { selfHeal, partyA, partyB } : new[] { partyA, partyB, selfHeal };
    aggregator.Add(sequence[0], 0, output, true, combinedHealing: true);
    aggregator.Add(sequence[1], 0, output, true, combinedHealing: true);
    Check(output.Count == 0, "Mixed healing must wait for combined expected count");
    aggregator.Add(sequence[2], 0, output, true, combinedHealing: true);
    Check(output.Count == 1 && output[0].Category == EventCategory.OutgoingHeal && output[0].Hits == 3
        && output[0].Amount == 600 && output[0].Overheal == 60 && output[0].ShieldAmount == 150
        && output[0].ExecutionId == 702 && output[0].TargetId == 0 && output[0].SourceId == 1,
        "Owned mixed cast totals and routing independent of recipient order");
}
output.Clear(); aggregator.Clear();
aggregator.Add(CombinedHeal(703, true, 100), 0, output, true, combinedHealing: true);
aggregator.Add(CombinedHeal(703, false, 200), 0, output, true, visible: false, combinedHealing: true);
aggregator.Add(CombinedHeal(703, false, 300), 0, output, true, visible: false, combinedHealing: true);
Check(output.Count == 1 && output[0].Category == EventCategory.IncomingHeal && output[0].Amount == 100
    && output[0].Hits == 1, "Only visible self-heal stays incoming");
output.Clear(); aggregator.Clear();
aggregator.Add(CombinedHeal(704, true, 100), 0, output, true, visible: false, combinedHealing: true);
aggregator.Add(CombinedHeal(704, false, 200), 0, output, true, combinedHealing: true);
aggregator.Add(CombinedHeal(705, false, 300), 0, output, true, combinedHealing: true);
aggregator.Add(CombinedHeal(704, false, 400), 0, output, true, combinedHealing: true);
Check(output.Count == 1 && output[0].ExecutionId == 704 && output[0].Amount == 600 && output[0].Hits == 2,
    "Filtered self advances only its own execution");
aggregator.Tick(2f, output);
Check(output.Count == 2 && output[1].ExecutionId == 705 && output[1].Amount == 300, "Incomplete cast times out independently");
output.Clear(); aggregator.Clear();
aggregator.Add(CombinedHeal(706, true, 100), 0, output, true);
aggregator.Add(CombinedHeal(706, false, 200), 0, output, true);
aggregator.Add(CombinedHeal(706, false, 300), 0, output, true);
Check(output.Count == 2 && output[0].Category == EventCategory.IncomingHeal && output[1].Amount == 500,
    "Disabled include-self retains directional counts");
output.Clear(); aggregator.Clear();
aggregator.Add(CombinedHeal(707, true, 100, combined: 0), 0, output, true, combinedHealing: true);
Check(output.Count == 1 && output[0].Category == EventCategory.IncomingHeal, "Unproven mixed execution not consolidated");
output.Clear(); aggregator.Clear();

SupportAoeScenarios.Test();

// Ownership cache capacity and timestamp boundaries.
var ownershipCapacity = new OwnershipMemory();
for (uint entity = 1; entity <= 256; entity++) ownershipCapacity.Remember(entity, 10, 100);
ownershipCapacity.Remember(256, 20, 200);
Check(ownershipCapacity.WasOwned(1, 10, 200) && ownershipCapacity.WasOwned(256, 20, 200), "Existing ownership update at capacity preserves other entries");
Check(!ownershipCapacity.WasOwned(256, 10, 200), "Ownership replacement changes owner");
ownershipCapacity.Remember(257, 30, 200);
Check(ownershipCapacity.WasOwned(257, 30, 5200), "New entity at capacity is stored and exact lifetime remains valid");
Check(!ownershipCapacity.WasOwned(1, 10, 200), "New entity at capacity evicts the oldest entry");
Check(ownershipCapacity.WasOwned(2, 10, 200) && ownershipCapacity.WasOwned(255, 10, 200) && ownershipCapacity.WasOwned(256, 20, 200), "New entity at capacity keeps other live entries");
Check(!ownershipCapacity.WasOwned(257, 30, 5201), "Ownership expires after lifetime");
ownershipCapacity.Remember(258, 30, 200);
Check(!ownershipCapacity.WasOwned(258, 30, 199) && !ownershipCapacity.WasOwned(258, 30, 200), "Backward clock invalidates ownership");

// Eviction prefers expired entries, then the oldest live entry, and never exceeds capacity.
var evictOldest = new OwnershipMemory();
for (uint entity = 1; entity <= 256; entity++) evictOldest.Remember(entity, 10, 1000 + entity);
evictOldest.Remember(500, 10, 1300);
Check(!evictOldest.WasOwned(1, 10, 1300) && evictOldest.WasOwned(2, 10, 1300) && evictOldest.WasOwned(500, 10, 1300), "Eviction removes exactly the oldest live entry");
evictOldest.Remember(1, 10, 1301);
Check(!evictOldest.WasOwned(2, 10, 1301) && evictOldest.WasOwned(1, 10, 1301) && evictOldest.WasOwned(3, 10, 1301), "Oldest entry follows updates");
var evictExpired = new OwnershipMemory();
for (uint entity = 1; entity <= 256; entity++) evictExpired.Remember(entity, 10, entity <= 100 ? 0 : 9000);
evictExpired.Remember(500, 10, 9001);
Check(evictExpired.WasOwned(101, 10, 9001) && evictExpired.WasOwned(256, 10, 9001) && evictExpired.WasOwned(500, 10, 9001), "Eviction keeps live entries when expired ones exist");
Check(!evictExpired.WasOwned(1, 10, 9001) && !evictExpired.WasOwned(100, 10, 9001), "Eviction drops expired entries");
var evictBackward = new OwnershipMemory();
for (uint entity = 1; entity <= 255; entity++) evictBackward.Remember(entity, 10, 100);
evictBackward.Remember(256, 10, 5000);
evictBackward.Remember(500, 10, 50);
Check(evictBackward.WasOwned(500, 10, 50) && !evictBackward.WasOwned(1, 10, 50), "Entries from a later clock are dropped at capacity");
var evictLoop = new OwnershipMemory();
for (uint entity = 1; entity <= 5000; entity++) evictLoop.Remember(entity, 10, 100 + entity);
var liveCount = 0;
for (uint entity = 1; entity <= 5000; entity++) if (evictLoop.WasOwned(entity, 10, 5100)) liveCount++;
Check(liveCount == 256 && evictLoop.WasOwned(5000, 10, 5100) && !evictLoop.WasOwned(4744, 10, 5100) && evictLoop.WasOwned(4745, 10, 5100), "Sustained inserts keep the newest 256 entries");

 
OwnershipScenarios.Test();

// Compare the allocation-reduced formatter against the original implementation.
string OriginalNumber(uint amount, ToucanTally.NumberFormat format)
{
    if (format == ToucanTally.NumberFormat.Full || amount < 1000)
        return amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    var value = amount < 1_000_000 ? amount / 1000f : amount / 1_000_000f;
    return value.ToString(value < 10 ? "F1" : "F0", System.Globalization.CultureInfo.InvariantCulture)
        + (amount < 1_000_000 ? "k" : "m");
}
var numbers = new uint[] { 0, 1, 999, 1000, 1050, 9949, 9950, 9999, 10000, 999999, 1000000, 9999999, 10000000, uint.MaxValue };
var random = new Random(12345);
foreach (var format in new[] { ToucanTally.NumberFormat.Full, ToucanTally.NumberFormat.Short })
{
    foreach (var amount in numbers)
        Check(ToucanTally.Formatting.NumberFormatter.Format(amount, format, "+", "!") == "+" + OriginalNumber(amount, format) + "!", "Number formatting boundary");
    for (var i = 0; i < 10000; i++)
    {
        var amount = (uint)random.NextInt64(0, (long)uint.MaxValue + 1);
        Check(ToucanTally.Formatting.NumberFormatter.Format(amount, format) == OriginalNumber(amount, format), "Number formatting parity");
    }
}
// Caster ownership resolution must match the original nested conditional for every input combination.
{
    static bool Original(bool isYou, bool hasNative, bool nativeYourPet, CasterLookupState live, bool liveYourPet, bool cached)
        => isYou || (hasNative
            ? nativeYourPet
            : live == CasterLookupState.Battle
                ? liveYourPet
                : live == CasterLookupState.Missing && cached);
    foreach (var isYou in new[] { false, true })
    foreach (var hasNative in new[] { false, true })
    foreach (var nativeYourPet in new[] { false, true })
    foreach (var live in new[] { CasterLookupState.Missing, CasterLookupState.NonBattle, CasterLookupState.Battle })
    foreach (var liveYourPet in new[] { false, true })
    foreach (var cached in new[] { false, true })
        Check(CasterOwnership.IsYours(isYou, hasNative, nativeYourPet, live, liveYourPet, (_, _) => cached, 7, 1)
            == Original(isYou, hasNative, nativeYourPet, live, liveYourPet, cached), "Caster ownership parity");

    var fallbackCalls = 0;
    bool Counting(uint entity, uint owner) { fallbackCalls++; return entity == 7 && owner == 1; }
    Check(CasterOwnership.IsYours(false, false, false, CasterLookupState.Missing, false, Counting, 7, 1) && fallbackCalls == 1, "Missing caster uses cached ownership");
    Check(!CasterOwnership.IsYours(false, false, false, CasterLookupState.Missing, false, Counting, 8, 1) && fallbackCalls == 2, "Missing caster rejects unowned entity");
    Check(!CasterOwnership.IsYours(false, false, false, CasterLookupState.NonBattle, false, Counting, 7, 1) && fallbackCalls == 2, "Existing non-battle caster must not use cached ownership");
    Check(!CasterOwnership.IsYours(false, false, false, CasterLookupState.Battle, false, Counting, 7, 1) && fallbackCalls == 2, "Live battle caster must not use cached ownership");
    Check(!CasterOwnership.IsYours(false, true, false, CasterLookupState.Missing, true, Counting, 7, 1) && fallbackCalls == 2, "Native caster pointer takes precedence over lookups");
    Check(CasterOwnership.IsYours(true, false, false, CasterLookupState.NonBattle, false, Counting, 7, 1) && fallbackCalls == 2, "Local player is always yours");
}
static List<(string Text, bool IsFallback, float X)> OriginalSplit(string text, FakeGlyphs source)
{
    var runs = new List<(string, bool, float)>(4);
    var x = 0f;
    var start = 0;
    if (text.Length == 0) return runs;
    var isFallback = source.UsesFallback(text[0]);
    var width = source.Advance(isFallback, text[0]);
    for (var i = 1; i < text.Length; i++)
    {
        var nextFallback = source.UsesFallback(text[i]);
        if (nextFallback != isFallback)
        {
            runs.Add((text[start..i], isFallback, x));
            x += width;
            start = i;
            isFallback = nextFallback;
            width = 0f;
        }
        width += source.Advance(isFallback, text[i]);
    }
    runs.Add((text[start..], isFallback, x));
    return runs;
}

// Text run splitting must match the original list-and-substring implementation.
{
    var glyphs = new FakeGlyphs();
    var alphabet = "abcxyzXYZ0123 !?\u03b2\u03b3\u65e5\u672c\u8a9e\u3042";
    var splitRandom = new Random(4242);
    var splitBuffer = new TextRun[256];
    for (var round = 0; round < 5000; round++)
    {
        var length = splitRandom.Next(0, 60);
        var chars = new char[length];
        for (var i = 0; i < length; i++) chars[i] = alphabet[splitRandom.Next(alphabet.Length)];
        var text = new string(chars);
        var expected = OriginalSplit(text, glyphs);
        var count = TextRunSplitter.Split(text, splitBuffer, glyphs);
        var same = count == expected.Count;
        for (var i = 0; same && i < count; i++)
            same = text.Substring(splitBuffer[i].Start, splitBuffer[i].Length) == expected[i].Text
                && splitBuffer[i].IsFallback == expected[i].IsFallback && splitBuffer[i].X == expected[i].X;
        Check(same, "Text run split parity");
    }
    var mixed = new TextRun[8];
    Check(TextRunSplitter.Split("", mixed, glyphs) == 0, "Empty text has no runs");
    Check(TextRunSplitter.Split("abc", mixed, glyphs) == 1 && mixed[0] is { Start: 0, Length: 3, IsFallback: false, X: 0f }, "Primary-only text is one run");
    Check(TextRunSplitter.Split("\u03b2\u03b3", mixed, glyphs) == 1 && mixed[0].IsFallback, "Fallback-only text is one run");
    Check(TextRunSplitter.Split("a\u03b2a", mixed, glyphs) == 3 && mixed[1] is { Start: 1, Length: 1, IsFallback: true } && mixed[1].X == glyphs.Advance(false, 'a') && mixed[2].X == glyphs.Advance(false, 'a') + glyphs.Advance(true, '\u03b2'), "Alternating text offsets accumulate advances");
    var numeric = new NumericGlyphs();
    Check(TextRunSplitter.Split("+123 Cure", mixed, numeric) == 3
        && mixed[0] is { Start: 0, Length: 1, IsFallback: true, X: 0f }
        && mixed[1] is { Start: 1, Length: 3, IsFallback: false, X: 1.5f }
        && mixed[2] is { Start: 4, Length: 5, IsFallback: true, X: 7.5f },
        "Numeric font keeps digits in the primary font and lays out missing labels in the fallback");
    var worst = new TextRun[6];
    Check(TextRunSplitter.Split("a\u03b2a\u03b2a\u03b2", worst, glyphs) == 6, "Worst case needs one run per character");
}
// A named periodic status without a source is only shown as yours when no one else shares it.
var shieldCandidate = new ShieldAttribution(1, 100, 10, true, false);
Check(shieldCandidate.CanDisplay(1, 2) && !shieldCandidate.HasHeal, "Own barrier is a display candidate on another target");
shieldCandidate.Merge(1, 100, 10, true, true);
Check(!shieldCandidate.Ambiguous && shieldCandidate.HasHeal, "Several status effects from one execution remain one candidate");
shieldCandidate.Merge(1, 100, 11, true, false);
Check(shieldCandidate.Ambiguous && !shieldCandidate.CanDisplay(1, 2), "A second execution of the same action is ambiguous");
var foreignShield = new ShieldAttribution(3, 100, 20, false, false);
Check(!foreignShield.CanDisplay(1, 2) && foreignShield.CanDisplay(1, 1), "Foreign-only shields are incoming only");
foreignShield.Merge(1, 100, 21, true, false);
Check(foreignShield.Ambiguous && !foreignShield.CanDisplay(1, 1), "Foreign then own shield cannot be attributed");
var ownShieldFirst = new ShieldAttribution(1, 100, 30, true, false);
ownShieldFirst.Merge(3, 200, 31, false, false);
Check(ownShieldFirst.Ambiguous && !ownShieldFirst.CanDisplay(1, 2), "Own then foreign shield cannot be attributed");
var changedShieldOwner = new ShieldAttribution(1, 100, 40, true, false);
changedShieldOwner.Merge(1, 100, 40, false, false);
Check(changedShieldOwner.Ambiguous, "Conflicting ownership is ambiguous");
Check(!new ShieldAttribution(1, 100, 50, true, false).CanDisplay(0, 2), "No local player means no shield display");
Check(ShieldAttribution.IsCurrent(100, 3100) && !ShieldAttribution.IsCurrent(100, 3101)
    && !ShieldAttribution.IsCurrent(100, 99), "Shield candidate expiration and backward clock");
Check(ShieldAttribution.EstimateGain(10000, 10, 25) == 1500
    && ShieldAttribution.EstimateGain(10000, 25, 10) == 0
    && ShieldAttribution.EstimateGain(10000, 25, 25) == 0, "Only positive net gauge gain is estimated");

var periodicEvidence = new PeriodicEvidence();
Check(!periodicEvidence.IsObserved(42, false) && !periodicEvidence.IsObserved(42, true), "Unobserved status has no packet evidence");
periodicEvidence.Observe(0, false);
Check(!periodicEvidence.IsObserved(0, false), "Combined tick does not identify a status");
periodicEvidence.Observe(42, false);
Check(periodicEvidence.IsObserved(42, false) && !periodicEvidence.IsObserved(42, true), "Damage evidence is isolated from healing");
periodicEvidence.Observe(42, false);
periodicEvidence.Observe(42, true);
Check(periodicEvidence.IsObserved(42, false) && periodicEvidence.IsObserved(42, true), "A status can independently tick for both kinds");
Check(!periodicEvidence.IsObserved(43, false), "Other statuses do not inherit evidence");
var independentEvidence = new PeriodicEvidence();
Check(!independentEvidence.IsObserved(42, false), "Evidence is scoped to the current plugin instance");

// Isolated simultaneous screen/native capture: status 861 carries a single
// Wildfire explosion, not a DoT. A named packet must not turn it into a
// repeating snapshot candidate. The same predicate gates native collection
// and matched legacy ticks; zero/unknown and ordinary statuses stay eligible.
Check(PeriodicEvidence.IsDelayedDamage(861), "Wildfire delayed damage classification");
Check(!PeriodicEvidence.IsDelayedDamage(0) && !PeriodicEvidence.IsDelayedDamage(1895)
    && !PeriodicEvidence.IsDelayedDamage(3872), "Unnamed, Biolysis and Thunder inputs remain eligible");
periodicEvidence.Observe(861, false);
Check(!periodicEvidence.IsObserved(861, false), "Wildfire cannot train periodic damage evidence");
periodicEvidence.Observe(1895, false);
Check(periodicEvidence.IsObserved(1895, false), "Genuine named periodic evidence remains supported");
foreach (var healingStatusId in new uint[] { 1219, 1220, 2685 })
{
    Check(PeriodicEvidence.IsTriggeredHeal(healingStatusId) && PeriodicEvidence.IsNonRepeating(healingStatusId, true),
        "Confirmed triggered heals must not enter repeating HoT authority");
    periodicEvidence.Observe(healingStatusId, true);
    Check(!periodicEvidence.IsObserved(healingStatusId, true), "Triggered healing cannot train repeating HoT evidence");
}
foreach (var healingStatusId in new uint[] { 315, 1911, 1944, 1835 })
{
    Check(!PeriodicEvidence.IsTriggeredHeal(healingStatusId), "Observed repeating HoT families remain eligible");
    periodicEvidence.Observe(healingStatusId, true);
    Check(periodicEvidence.IsObserved(healingStatusId, true), "Named HoT evidence remains supported");
}
Check(!PeriodicEvidence.IsTriggeredHeal(0) && !PeriodicEvidence.IsTriggeredHeal(861)
    && !PeriodicEvidence.IsNonRepeating(1219, false) && !PeriodicEvidence.IsNonRepeating(861, true),
    "Unnamed and opposite-kind inputs retain classification");

Check(PeriodicOwnership.Classify(0, 0) == PeriodicOwner.NotYours, "Status not on the target is not yours");
Check(PeriodicOwnership.Classify(0, 2) == PeriodicOwner.NotYours, "Foreign-only status is not yours");
Check(PeriodicOwnership.Classify(1, 0) == PeriodicOwner.Yours, "Own-only status is yours");
Check(PeriodicOwnership.Classify(2, 0) == PeriodicOwner.Yours, "Several own instances remain yours");
Check(PeriodicOwnership.Classify(1, 1) == PeriodicOwner.Ambiguous, "Shared status is ambiguous");
Check(PeriodicOwnership.Classify(-1, 0) == PeriodicOwner.NotYours, "Negative counts are never yours");
Check(PeriodicOwnership.ClassifySource(true, 3, false) == PeriodicOwner.NotYours, "Known foreign source cannot be inferred as owned");
Check(PeriodicOwnership.ClassifySource(true, 1, true) == PeriodicOwner.Yours, "Known owned source remains owned");
Check(PeriodicOwnership.ClassifySource(true, 0, false) == null, "Matched source-less tick remains unknown");
Check(PeriodicOwnership.ClassifySource(true, 0, true) == null, "Zero source is never proof of ownership");
Check(PeriodicOwnership.NormalizeSource(0xE0000000u) == 0, "Invalid entity sentinel is absent periodic source");
Check(PeriodicOwnership.NormalizeSource(0) == 0 && PeriodicOwnership.NormalizeSource(0x10000001u) == 0x10000001u,
    "Preserve real periodic source IDs");
Check(PeriodicOwnership.ClassifySource(true, 0xE0000000u, false) == null,
    "No-entity sentinel cannot veto combined DoT share as a foreign actor");
Check(PeriodicOwnership.ClassifySource(true, 0xE0000000u, true) == null,
    "No-entity sentinel cannot establish ownership");
var allianceTicks = new TickMemory();
allianceTicks.Remember(TickKind.Dot, 2, 10000, PeriodicOwnership.NormalizeSource(0xE0000000u),
    share: (1, 10, 42, 0.1, null));
allianceTicks.Remember(TickKind.Dot, 2, 10000, 3, 42, sourceOwner: PeriodicOwner.NotYours);
Check(allianceTicks.TryTake(TickKind.Dot, 2, 10000, out var allianceSource, out var allianceStatus, out var allianceShare)
    && allianceSource == 0 && allianceStatus == 0 && allianceShare?.Own == 1
    && allianceShare?.Total == 10 && allianceShare?.Fraction == 0.1
    && PeriodicOwnership.ClassifySource(true, allianceSource, false) == null,
    "Combined alliance tick retains estimated share despite invalid source sentinel");
Check(allianceTicks.TryTake(TickKind.Dot, 2, 10000, out allianceSource, out allianceStatus)
    && allianceSource == 3 && allianceStatus == 42
    && PeriodicOwnership.ClassifySource(true, allianceSource, false) == PeriodicOwner.NotYours,
    "Real foreign same-amount tick still rejected independently");
Check(PeriodicOwnership.ClassifySource(false, 3, false) == null, "Unmatched source is not evidence");
var sourcePolicyTicks = new TickMemory();
sourcePolicyTicks.Remember(TickKind.Dot, 2, 100, 3, 0, (1, 2, 10, 0.5, null));
sourcePolicyTicks.Remember(TickKind.Dot, 2, 100, 0, 0, (1, 2, 10, 0.5, null));
Check(sourcePolicyTicks.TryTake(TickKind.Dot, 2, 100, out var policySource, out var policyStatus, out var policyShare)
    && policyStatus == 0 && policyShare.HasValue && policyShare.Value.Own == 1
    && PeriodicOwnership.ClassifySource(true, policySource, false) == PeriodicOwner.NotYours,
    "Unnamed foreign DoT remains foreign even with an owned status snapshot");
Check(sourcePolicyTicks.TryTake(TickKind.Dot, 2, 100, out policySource, out policyStatus, out policyShare)
    && policyStatus == 0 && policyShare.HasValue
    && PeriodicOwnership.ClassifySource(true, policySource, false) == null,
    "Following combined source-less tick still permits estimation");
Console.WriteLine("Correlation and formatting regression tests passed.");
StressScenarios.Run();
if (Array.IndexOf(args, "--benchmark") >= 0)
{
    void Measure(string name, Func<uint, string> format)
    {
        const int iterations = 200000;
        for (var i = 0; i < 10000; i++) _ = format(numbers[i % numbers.Length]);
        var watch = new System.Diagnostics.Stopwatch();
        var before = GC.GetAllocatedBytesForCurrentThread();
        watch.Start();
        var checksum = 0L;
        for (var i = 0; i < iterations; i++) checksum += format(numbers[i % numbers.Length]).Length;
        watch.Stop();
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"{name}: {watch.Elapsed.TotalMilliseconds:F2} ms, {bytes / (double)iterations:F2} bytes/op, checksum {checksum}");
    }
    Measure("Original decorated short", amount => "+" + OriginalNumber(amount, ToucanTally.NumberFormat.Short) + "!");
    Measure("Optimized decorated short", amount => ToucanTally.Formatting.NumberFormatter.Format(amount, ToucanTally.NumberFormat.Short, "+", "!"));

    void MeasureOperation(string name, int iterations, Func<int, long> operation)
    {
        for (var i = 0; i < Math.Min(iterations, 10000); i++) _ = operation(i);
        var watch = new System.Diagnostics.Stopwatch();
        var before = GC.GetAllocatedBytesForCurrentThread();
        watch.Start();
        var checksum = 0L;
        for (var i = 0; i < iterations; i++) checksum += operation(i);
        watch.Stop();
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"{name}: {watch.Elapsed.TotalMilliseconds:F2} ms, {bytes / (double)iterations:F2} bytes/op, {watch.Elapsed.TotalMilliseconds * 1e6 / iterations:F1} ns/op, checksum {checksum}");
    }

    // Fallback-font text splitting: original list and substrings against slices in a reusable buffer.
    var splitTexts = new[] { "Fate Projection \u03b2", "\u30d2\u30fc\u30e9\u30fc \u65e5\u672c\u8a9e 123", "Plain Latin text", "a\u03b2a\u03b2a\u03b2a\u03b2" };
    var benchGlyphs = new FakeGlyphs();
    var benchBuffer = new TextRun[64];
    MeasureOperation("Original run split", 500000, i =>
    {
        var runs = OriginalSplit(splitTexts[i & 3], benchGlyphs);
        var total = 0L;
        foreach (var run in runs) total += run.Text.Length;
        return total;
    });
    MeasureOperation("Optimized run split", 500000, i =>
    {
        var text = splitTexts[i & 3];
        var count = TextRunSplitter.Split(text, benchBuffer, benchGlyphs);
        var total = 0L;
        for (var r = 0; r < count; r++) total += benchBuffer[r].Length;
        return total;
    });

    // Use independent monotonic clocks, including warmup, for directly comparable churn.
    var oldOwnership = new ClearOnFullOwnership();
    var scanOwnership = new ScanOwnership();
    var newOwnership = new OwnershipMemory();
    for (uint entity = 1; entity <= 256; entity++)
    {
        oldOwnership.Remember(entity, 10, 0);
        scanOwnership.Remember(entity, 10, 0);
        newOwnership.Remember(entity, 10, 0);
    }
    long oldAt = 0, scanAt = 0, newAt = 0;
    MeasureOperation("Original ownership insert (clears cache)", 200000, _ => { ++oldAt; oldOwnership.Remember((uint)(oldAt + 1000), 10, oldAt); return 1; });
    MeasureOperation("1.4.1.27 ownership insert (scan eviction)", 200000, _ => { ++scanAt; scanOwnership.Remember((uint)(scanAt + 1000), 10, scanAt); return 1; });
    MeasureOperation("Ordered ownership insert (pooled eviction)", 200000, _ => { ++newAt; newOwnership.Remember((uint)(newAt + 1000), 10, newAt); return 1; });
    var oldKept = 0; var scanKept = 0; var newKept = 0;
    for (var i = 0; i < 256; i++)
    {
        if (oldOwnership.WasOwned((uint)(oldAt + 1000 - i), 10, oldAt)) oldKept++;
        if (scanOwnership.WasOwned((uint)(scanAt + 1000 - i), 10, scanAt)) scanKept++;
        if (newOwnership.WasOwned((uint)(newAt + 1000 - i), 10, newAt)) newKept++;
    }
    Check(scanKept == 256 && newKept == 256, "Selective ownership cache must retain all recent entries");
    Console.WriteLine($"Newest 256 entities still remembered after sustained churn: original {oldKept}, scan {scanKept}, ordered {newKept}");

    // Common case: existing companion refreshed and queried without eviction.
    MeasureOperation("1.4.1.27 ownership refresh/lookup", 200000, i =>
    {
        ++scanAt;
        uint entity = (uint)(i % 8 + 1);
        scanOwnership.Remember(entity, 10, scanAt);
        return scanOwnership.WasOwned(entity, 10, scanAt) ? 1 : 0;
    });
    MeasureOperation("Ordered ownership refresh/lookup", 200000, i =>
    {
        ++newAt;
        uint entity = (uint)(i % 8 + 1);
        newOwnership.Remember(entity, 10, newAt);
        return newOwnership.WasOwned(entity, 10, newAt) ? 1 : 0;
    });
}

// Deterministic stand-in for the primary and fallback fonts: Latin letters, digits and punctuation are primary.
readonly struct FakeGlyphs : IGlyphSource
{
    public bool UsesFallback(char c) => c > 0x2FF;
    public float Advance(bool fallback, char c) => fallback ? 1.5f + c % 7 * 0.25f : 0.5f + c % 5 * 0.125f;
}

// Numeric font stand-in, with letters, spaces and signs borrowed from the fallback.
readonly struct NumericGlyphs : IGlyphSource
{
    public bool UsesFallback(char c) => c is < '0' or > '9';
    public float Advance(bool fallback, char c) => fallback ? 1.5f : 2f;
}

// The previous ownership cache, kept only so the benchmark can compare it with the selective eviction.
sealed class ClearOnFullOwnership
{
    private readonly Dictionary<uint, (uint Owner, long At)> entries = new();
    public void Remember(uint entity, uint owner, long now)
    {
        if (entity == 0 || owner == 0) return;
        if (entries.Count >= 256)
        {
            if (entries.ContainsKey(entity)) { entries[entity] = (owner, now); return; }
            entries.Clear();
        }
        entries[entity] = (owner, now);
    }
    public bool WasOwned(uint entity, uint owner, long now)
    {
        if (!entries.TryGetValue(entity, out var entry)) return false;
        if (now < entry.At || now - entry.At > 5000) { entries.Remove(entity); return false; }
        return owner != 0 && entry.Owner == owner;
    }
}
