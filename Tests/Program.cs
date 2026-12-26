using Pranata.Core;
int fail = 0;
void Check(bool ok, string name) { Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}"); if (!ok) fail++; }

var l = new Layout();
l.Fences.Add(new Fence { Title = "Docs", Rules = Layout.ParseRules("pdf, *.DOCX .txt") });
Check(string.Join("|", l.Fences[0].Rules) == ".pdf|.docx|.txt", "rules parsed");
Check(l.AutoSort(new[] { "a.PDF", "b.png", "c.txt" }) == 2, "auto-sort matches");
Check(l.AutoSort(new[] { "a.pdf" }) == 0, "no duplicates");
l.TakeSnapshot("s");
l.Fences[0].Items.Clear();
Check(l.Restore("s") && l.Fences[0].Items.Count == 2, "snapshot restores");
var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
l.Save(file); l.Save(file);
Check(Layout.Load(file).Fences[0].Title == "Docs", "save and load");
File.WriteAllText(file, "{broken");
Check(Layout.Load(file).Fences.Count == 0 && File.Exists(file + ".bad"), "damaged file backed up");

var themed = new Layout(); var plain = new Fence();
themed.Fences.Add(plain); themed.Look.Background = "#FAF9F6";
Check(themed.LookFor(plain).Background == "#FAF9F6", "theme reaches fences without their own color");

File.WriteAllText(file, "{\"Fences\":[{\"Items\":null,\"Rules\":null,\"Width\":-5}],\"Look\":null,\"Snapshots\":null}");
bool survived;
try { var bad = Layout.Load(file); bad.AutoSort(new[] { "a.pdf" }); survived = bad.Fences[0].Width > 0 && bad.LookFor(bad.Fences[0]) != null; }
catch (Exception) { survived = false; }
Check(survived, "null and out-of-range values in a layout are repaired");

var two = new Layout(); Fence first = new(), second = new();
two.Fences.Add(first); two.Fences.Add(second);
two.AddItem(first, "x.txt"); two.AddItem(second, "X.TXT");
Check(first.Items.Count == 0 && second.Items.Count == 1, "an item lives in one fence");

File.WriteAllText(file, "{\"Fences\":[{\"Color\":\"#1E293B\"},{\"Color\":\"#312E81\"}]}");
var old = Layout.Load(file);
Check(old.Fences[0].Tint is null && old.Fences[1].Tint == "#312E81", "old colors migrate");

var dir = Directory.CreateTempSubdirectory().FullName;
foreach (var n in new[] { "a.txt", "b.txt", "z.txt" }) File.WriteAllText(Path.Combine(dir, n), "");
File.SetLastWriteTimeUtc(Path.Combine(dir, "z.txt"), DateTime.UtcNow.AddDays(1));
Check(Path.GetFileName(Layout.ListFolder(dir, SortMode.Newest, "", 2)[0]) == "z.txt", "portal sorts before the limit");
Check(Layout.ListFolder(dir, SortMode.Name, "z", 2).Count == 1, "portal search covers files past the limit");

var clicks = new DoubleClick();
bool Press(uint t, int x) => clicks.Press(t, x, 0, 500, 4, 4);
Check(!Press(1000, 0) && Press(1200, 1), "two quick presses are a double-click");
Check(!Press(1300, 1), "a third press does not fire again");
clicks.Reset();
Check(!Press(2000, 0) && !Press(2600, 0), "slow presses are ignored");
clicks.Reset();
Check(!Press(3000, 0) && !Press(3100, 30), "distant presses are ignored");
clicks.Reset();
Check(!Press(uint.MaxValue - 50, 0) && Press(50, 0), "tick counter wrap");
return fail;
