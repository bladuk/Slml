# SLML and SLSS testing guide

SlmlTestLab targets a DisplayKit-capable SCP: Secret Laboratory server with **LabAPI 2.0.0-beta.2**. Use a test server and two clients on the matching game build for the recipient and late-join checks. One client is enough for the markup and binding checks. Opening a HUD or showing a toast changes only the test UI.

## Build and install

Build from the repository root with the .NET 10 SDK and the .NET Framework 4.8 targeting pack. Point `ScpSlReferences` at the matching beta dedicated server’s Managed directory, which supplies the game, Unity, Mirror, and command assemblies. The project pins the LabAPI prerelease package exactly. [Northwood.LabAPI on NuGet](https://www.nuget.org/packages/Northwood.LabAPI/2.0.0-beta.2)

```powershell
$refs = 'C:\path\to\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed'
dotnet msbuild Examples/SlmlTestLab/SlmlTestLab.csproj -restore -p:RestorePackagesConfig=true -p:Configuration=Release "-p:ScpSlReferences=$refs"
```

Stop the test server before installing the Release files from `Examples/SlmlTestLab/bin/Release/net48`.

| Files | Destination under the server’s LabAPI directory |
| --- | --- |
| `SlmlTestLab.dll` | `plugins/<port>/` |
| `Slml.dll`, `Slml.Core.dll`, `Slml.Components.dll` | `dependencies/<port>/` |

Use the dedicated server’s bundled LabAPI and game DLLs. Use one matching set of SLML DLLs across the port and global dependency directories. The LabAPI directory is under `%APPDATA%\SCP Secret Laboratory` on Windows and `~/.config/SCP Secret Laboratory` on Linux. [LabAPI plugin installation](https://github.com/northwood-studios/LabAPI/wiki/Installing-Plugins)

Start the server and look for the SlmlTestLab enabled message. Use **`.slmltest help`** in the connected game client’s developer console and **`slmltestglobal help`** in the dedicated server console. The leading dot is part of the client input. The test canvases start closed each round.

## 1. Check personal and shared rendering

1. As player A, run `.slmltest open`. Close the console to see the personal panel on the left. Check your display name, shared counter `00`, local counter `000`, and stage 0 between “Before the branch” and “After the branch.” The panel should show a cyan left border and a gold right border. The base sheet makes the panel compact, the override sheet supplies the gold border, and the invocation supplies the cyan border. Check the different heading and row fonts and the inherited text colors.
2. Leave B disconnected. Run `slmltestglobal show` and `slmltestglobal count` on the server. A should see the global panel on the top right and `01` in both panels. B should see the same shared panel and value upon joining. B gets a personal panel only after running `.slmltest open`.
3. On A, run `.slmltest stage 1`, then `.slmltest stage 2`, then `.slmltest stage 0`. Verify one badge per stage in the same sibling position. B’s badge stays at stage 0. Check A’s displayed role after becoming alive or switching to spectator, then run `.slmltest refresh` to read the current `Player.IsAlive`.
4. On A, run `.slmltest capture`, `.slmltest step`, and `.slmltest status`. A’s local counter becomes `001`, score becomes `1.3`, optional text becomes `[present]`, and the counter reference reports `same`. A second step clears the optional text to `[]`. B’s local counter stays unchanged. Run `.slmltest stage 1` and check status again. The branch is 1 and the captured counter now reports `replaced or absent` because rebuilding the structure replaces native elements.
5. Run `.slmltest layout`. The layout probe disappears and status still reports `layout probe in tree=True`. Toggle it back. The global panel’s CDATA line and the personal escaped-text line should display their braces literally.

## 2. Exercise loops, component props, and subscriptions

Start fresh with `.slmltest open`. In status, expect two group titles and three visible rows. The editable group starts with `00 Alpha` and `02 Bravo`, because source index `01` is filtered. The fixed group starts with `00 Charlie`. Check the separate “Default title · 07” card and its fallback slot. The two repeated components have supplied “End of …” slot lines that use the caller’s group name.

| Client commands on A | Expected result after any exit fade finishes |
| --- | --- |
| `capture`, then `list edit`, then `status` | The first visible editable row becomes `Alpha*` and the captured counter stays the same. |
| `list move` | The editable order becomes Bravo then Alpha*, with source indices `01` and `02`. Charlie stays in the fixed group. |
| `list replace` | The first source entry, formerly filtered, becomes `00 Replacement`. Four rows are visible across the two groups. |
| `list remove`, then `list add` | Alpha* exits and a new `Added 1` row appears at the end of the editable collection. |
| `list clear` | The editable group retains its title and supplied slot, and only Charlie remains visible. |
| `list swap`, then `list old` | The editable group shows `00 Fresh source`. Mutating the previous collection leaves that visible row in place. |

Prefix each table entry with `.slmltest`. Throughout the sequence, B should retain their original rows. To repeat the sequence, use `.slmltest open`.

Run `.slmltest observe off` then `.slmltest step`. The command reports a new model counter, and the displayed counter stays at the previous value. Run `.slmltest refresh` to apply the change. Run `.slmltest observe on`, then `.slmltest step` again and check that the display updates on its own. Run `slmltestglobal count` and verify the subscribed personal panels also pick up the shared model change.

## 3. Check animation, progress, and failure recovery

1. Use `.slmltest width wide` and `.slmltest width narrow`. The swatch should animate both width and color over 1.8 seconds. Retarget before it finishes and watch it continue from the current width and color. Run `.slmltest width pixels` to change the unit. Width snaps to 120 px while the color still animates. After it settles, `.slmltest width hold` leaves the current width in place because the binding now returns null. Repeat a width change with observation off and apply it with `.slmltest refresh`.
2. Run `.slmltest progress 10`, `.slmltest progress 60`, and `.slmltest progress 110`. Check the unlabeled bar, centered percentage label, and range label above the track at empty, half, and full. At `progress 130`, the fill and percentage stay at 100% and the range label shows the raw value. A counter captured before these changes should still report `same` if no other command changes the tree.
3. Use `.slmltest notice` to mount the inline stock toast, then toggle it off. Its layout space should remain through the exit fade. Toggle it back on during that fade to test reversal. Run `.slmltest list remove` on the initial rows and watch the departing row hold its place while fading. During a width transition, use `.slmltest list move` on a fresh panel and watch the surviving rows for spurious entrance fades.
4. Run `.slmltest open absent`. Status should show `Canvas mounted=False` after opening. Run `.slmltest root` to mount the subscribed view, repeat to fade it out, and run it a third time to restore a single canvas. Run `slmltestglobal root` with the shared view open to repeat the test for everyone. Have B join during a shared fade and check the final state on both clients. Try `.slmltest close` during a personal fade and verify immediate removal.
5. With a visible subscribed personal panel, run `.slmltest fault getter`. The deliberately throwing getter activates and the server logs the refresh failure. The last successful panel should remain visible. Run `.slmltest fault clear` then `.slmltest step` to verify recovery. Repeat with `.slmltest fault prop` and look for a diagnostic naming the `Number` prop. To check a synchronous failure, turn observation off, set either fault, and run `.slmltest refresh`. The command should fail and report the error. Clear the fault, refresh, then turn observation back on.

## 4. Check file resources and diagnostics

On startup the plugin copies its editable personal layout, relative component, and both stylesheets into `configs/<port>/SlmlTestLab/views/` if the corresponding files are missing. Keep a backup of any edited files. Disk changes take effect each time a tester runs `.slmltest open disk`.

1. Edit the card title in `Personal.slml` and change the right border color in `Override.slss`. Run `.slmltest open disk` and check both edits. Run `.slmltest open embedded` to compare against the original. The shared HUD uses an embedded manifest reference for its stylesheet.
2. Introduce an invalid property such as `bad-property: 1;` inside the `.compact` rule in `Override.slss`. Run `.slmltest open disk`. The command should fail with a source location and the previously open HUD should remain usable.
3. Restore the stylesheet. Temporarily change `./RowGroup.slml` in the disk canvas to a missing file and run `.slmltest open disk` again. Check the missing resource diagnostic and restore the correct path. Run the command once more to confirm the disk HUD opens again.

## 5. Check toast queues and cleanup

1. Run `slmltestglobal toast` on the server and `.slmltest toast` on A. The server queues two shared toasts at top center and A queues two personal toasts at bottom right. B sees the shared toasts and can run their own personal pair independently. The second message in each queue should mount after the first has spent three seconds on screen and finished its exit fade.
2. Run `.slmltest toast TopLeft CenterRight` and `.slmltest toast CenterLeft BottomLeft`. Then use `.slmltest toast TopRight BottomCenter` and `.slmltest toast Center BottomRight`. With the shared top-center default, these cover all nine positions. Wait for each pair to finish, or watch all four pairs in queue order. Verify the second toast in each pair moves to its specified position.
3. Disconnect A with a personal HUD and a pair of toasts in progress. A should reconnect with no personal panel or leftover queued toasts. B’s personal UI and the shared UI should keep working. `slmltestglobal status` should report one fewer personal view if A had one open.
4. With visible and absent roots, an active fade, and queued toasts, run `roundrestart` in the dedicated server console. Check that the canvases and pending toasts disappear and that new views can be opened. `slmltestglobal reset` exercises the same cleanup on demand.
5. For a live disable and enable check, use a host tool that can disable and enable this individual LabAPI plugin while clients remain connected. Verify that disabling removes visible views and pending toasts immediately. Enable again and check that commands open exactly one view per recipient. If your server tooling only supports restarting the process, record startup after a restart as a separate check.

## Report results

For each numbered section, record pass, fail, or skipped. Include the game build, LabAPI version, the SLML commit or DLL build, client count, resolution and UI scale, the exact commands, and expected versus observed behavior. For fades and late joins, include the timing and a short recording if possible. For failures, include the first relevant server or client log entry. The two deliberate faults and the disk edits in section 4 are expected to produce errors.

The [repository host checklist](../../Tests/HostValidation.md) also covers Rider editor behavior and additional renderer cases.
