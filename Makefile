GODOT ?= godot
GAME := game
WEB_PORT ?= 8765

.PHONY: sim-test balance-rules bots-build bots-quick mac-mono ui-newcomer-guided tutorial-bot ui-newcomer parade content-check play-valley belt-golden bosses difficulty colossus-sweep enemy-sweep quiet compile-check docs-deploy play-accepted run shots import web web-build web-serve web-templates balance watch sieve owner-check exact play-exact

# Open the cast showcase in a Godot window.
run:
	$(GODOT) --path $(GAME) scenes/cast_showcase.tscn

# Take the day, fight and night screenshots into game/docs/screenshots, then quit.
shots:
	$(GODOT) --path $(GAME) scenes/cast_showcase.tscn -- --shots

# Import the models and textures (needed once after new assets land).
import:
	$(GODOT) --headless --path $(GAME) --import

# Install only the web export templates (about 40 MB, not the full 1.2 GB pack).
web-templates:
	python3 -I $(GAME)/tools/fetch_web_templates.py 4.6.3

# Export the web build into game/build/web.
web-build:
	mkdir -p $(GAME)/build/web
	$(GODOT) --headless --path $(GAME) --export-release Web build/web/index.html

# Serve the web build on http://127.0.0.1:$(WEB_PORT)/
web-serve:
	python3 -m http.server $(WEB_PORT) --bind 127.0.0.1 --directory $(GAME)/build/web

# Export, then serve.
web: web-build web-serve

# ----- the Unity twin of the same scene, for comparing the two engines -----
UNITY ?= /Applications/Unity/Hub/Editor/6000.3.24f1/Unity.app/Contents/MacOS/Unity
UPROJ := $(CURDIR)/unity
ULOGS := $(CURDIR)/unity/Logs
UNITY_WEB_PORT ?= 8766

# Nothing heavy starts while something heavy runs (Yassine, 6 Nov, after the 10:51 panic): every build, shot, icon,
# click and check target runs `quiet` first, which refuses and names what is still alive: a copy of the game,
# a Unity process (editor or batch), a dotnet build or test, a bot sweep. `make quiet` alone tells you the state.
quiet:
	@bash tools/quiet.sh

# Every Unity run, build, playtest and launch holds the build lock (CONTRACT.md section 7b2).
LOCKED := $(CURDIR)/unity/tools/with-lock.sh
LOCK_ONLY := $(LOCKED) --no-grant
# 21 Nov (bots): no dotnet helper process outlives the command that started it (MSBuild nodes, the build server, the compiler
# server): they held pipes open, so `make x | tail` never ended, and make quiet saw them as a run still going.
export MSBUILDDISABLENODEREUSE := 1
export DOTNET_CLI_USE_MSBUILD_SERVER := 0
export UseSharedCompilation := false
# 23 Nov (design): no make target needs the network. The package audit (NU1900 when nuget.org is out of reach, an error under the rules'
# warnings as errors) is off, and a package source that cannot be reached is skipped: the packages sit in the local cache.
export NuGetAudit := false
export RestoreIgnoreFailedSources := true
# 21 Nov (design): a bot run (tournament, sweeps, plan films) is a heavy CPU job: it holds the same lock as a Unity build, so the push
# gate's guided games and a build wait for it instead of failing beside it. Start bot runs through these targets, never a bare dotnet run.
comma := ,
# 26 Nov (FTT-089, Codex review): every heavy run goes under GUARD inside the lock: it waits while his game is open and stops itself if
# he opens it mid run (exit 75, "STOPPED, his game opened"). The learners resume from their saved state; plan-search takes --resume.
GUARD = bash $(CURDIR)/tools/while_game_closed.sh
HEADLESS = $(LOCK_ONLY) $(GUARD) $(DOTNET) run -c Release --project tools/headless

# 22 Nov (design): the learner (feed-the-towers-learner, tools/learner/) trains overnight in chunks. Each chunk is a heavy CPU job, so it
# holds the build lock like a bot run: a Unity build or the push gate waits for the chunk to end, and a chunk waits for them.
# tools/learner/chunk.sh is the learner's own script; ARGS passes its options. make learner-chunk ARGS="..."
# 23 Nov (his decision: both learners train at once, 6 games each on the 12 cores): --pair lets one chunk of each learner share a
# turn; a build, a test run, a bot run or the push waiting ahead still goes before the next chunk (unity/tools/with-lock.sh).
learner-chunk:
	$(LOCK_ONLY) --pair learner $(GUARD) bash tools/learner/chunk.sh $(ARGS)

# 23 Nov (design): the concept learner (feed-the-towers-concept-learner, tools/concept-learner/) runs the same way: its own
# tools/concept-learner/chunk.sh under the build lock, served in arrival order. make concept-learner-chunk ARGS="..."
concept-learner-chunk:
	$(LOCK_ONLY) --pair concept-learner $(GUARD) bash tools/concept-learner/chunk.sh $(ARGS)

# 23 Nov (design, concept-learner): his balance rules (tools/concept-learner/balance-rules.json: his words, what is measured, the range)
# played on copies of the content, one line per rule, written to tools/concept-learner/out/balance-rules.txt. Report only, it never
# fails (some rules are out of range on purpose while the economy is tuned). BRAIN=yes adds the rules that need the trained weights.
balance-rules:
	$(LOCK_ONLY) --pair concept-learner $(GUARD) bash tools/concept-learner/chunk.sh rules $(if $(BRAIN),--brain yes)

# 23 Nov (design): the build lock serves in arrival order, so a run that ends and asks again waits behind runs already waiting.
# Proven on a lock of its own (never the real one), about 12 seconds; the push check runs it too.
lock-check:
	bash unity/tools/lock_order_check.sh
	bash docs/tools/architecture/bots_stamp_check.sh

# Open the Unity project in the Unity editor.
unity-open:
	open -a $(UNITY) --args -projectPath $(UPROJ)

# Checks the numbers and flags in content/ (one line per failure). To be made a step of mac once it passes.
content-check:
	python3 -I content/audit.py
	python3 -I content/tests/test_night5_advice.py
	python3 -I content/tests/test_night_strength.py
	python3 -I content/tests/test_maker_doors.py
	@if [ -f docs/tools/architecture/guided-off.txt ]; then echo "guided games off: $$(head -1 docs/tools/architecture/guided-off.txt)"; else $(MAKE) --no-print-directory ui-newcomer-guided; fi   # 16 Nov: both guided games played to the end; off while guided-off.txt exists (FTT-506)

# Map shots (20 Nov, his ask): the whole map large enough to zoom to a tile, plus labelled close-ups, into tmp/map-shots/<map>/ (throwaway, ignored).
# make map-shot MAP=abbey [SPOT=ramp-plateau_2]; tower sight from the rules: make map-shot MAP=abbey SIGHT=content/his-bases/n3.json (or SIGHT=start)
map-shot:
	python3 docs/map/map_shot.py $(MAP) $(if $(SIGHT),--sight $(filter-out start,$(SIGHT)),$(SPOT))

# Map sheet (26 Nov, FTT-145): draw a map from a small rules file, or measure any map drawing. The picture goes to tmp/map-sheet/.
# make map-sheet-draw SHEET=content/maps/designs/two-gates.sheet.json
# make map-sheet-measure DESIGN="content/maps/designs/two-gates.map.json content/maps/designs/abbey-copy.map.json"
map-sheet-draw:
	python3 -I content/map_sheet.py draw $(or $(SHEET),content/maps/designs/two-gates.sheet.json)

map-sheet-measure:
	python3 -I content/map_sheet.py measure $(or $(DESIGN),content/maps/designs/two-gates.map.json)

# The calculator per night and per side on a sheet's drawing: pay, kill, deliver, only that side's towers, a night over 1.0 flagged.
map-sheet-calc:
	python3 -I content/map_sheet.py calc $(or $(SHEET),content/maps/designs/two-gates.sheet.json)

map-sheet-test:
	python3 -I content/tests/test_map_sheet.py

# No bare grey rock floor on any map (FTT-285): the settle code, the map check and every map file.
bare-rock-test:
	python3 -I content/tests/test_bare_rock.py

# Build the Mac app into unity/build/mac.
unity-mac: quiet
	$(LOCKED) $(UNITY) -batchmode -quit -projectPath $(UPROJ) -executeMethod Hollowtide.Editor.Build.Mac -logFile $(ULOGS)/build-mac.log

# Run the Mac app in a window.
unity-run:
	open $(UPROJ)/build/showcase/CastShowcase.app

# Take the Unity screenshots into game/docs/screenshots (named unity-*.png), then quit.
unity-shots:
	SHOTS_DIR=$(CURDIR)/game/docs/screenshots $(UPROJ)/build/showcase/CastShowcase.app/Contents/MacOS/CastShowcase -screen-width 1600 -screen-height 900 -screen-fullscreen 0 -shots -logFile $(ULOGS)/shots.log

# Build the UI test scene (the UI with a fake game) as a Mac app into unity/build/ui-mac.
unity-ui-mac: quiet
	$(LOCKED) $(UNITY) -batchmode -quit -projectPath $(UPROJ) -executeMethod Hollowtide.UI.Editor.UiBuild.Mac -logFile $(ULOGS)/ui-build-mac.log

# shift-ui's private check: build the UI test scene (the UI on a fake game, never shown to players),
# then take its screenshots into unity/build/ui-shots (named ui-*.png) and quit.
ui-shots: quiet
	$(LOCKED) $(MAKE) --no-print-directory ui-shots-steps
	@if [ -s unity/build/ui-shots/ui-overlaps.txt ]; then echo "ui-shots: a button covers text, see unity/build/ui-shots/ui-overlaps.txt"; cat unity/build/ui-shots/ui-overlaps.txt; exit 1; fi

# One grant, one run: the build and the shots go under one lock.
ui-shots-steps:
	$(UNITY) -batchmode -quit -projectPath $(UPROJ) -executeMethod Hollowtide.UI.Editor.UiBuild.Mac -logFile $(ULOGS)/ui-build-mac.log
	mkdir -p $(UPROJ)/build/ui-shots
	bash tools/one-game.sh
	open -g -n -W --env UI_SHOTS_DIR=$(UPROJ)/build/ui-shots $(UPROJ)/build/ui-mac/HollowtideUI.app --args -screen-width 1600 -screen-height 900 -screen-fullscreen 0 -ApplePersistenceIgnoreState YES -uishots -logFile $(ULOGS)/ui-shots.log

# The same, as a phone sees it: into unity/build/ui-shots-touch (named touch-*.png) at an iPhone landscape size.
ui-shots-touch: quiet
	$(LOCKED) $(MAKE) --no-print-directory ui-shots-touch-steps

ui-shots-touch-steps:
	$(UNITY) -batchmode -quit -projectPath $(UPROJ) -executeMethod Hollowtide.UI.Editor.UiBuild.Mac -logFile $(ULOGS)/ui-build-mac.log
	mkdir -p $(UPROJ)/build/ui-shots-touch
	bash tools/one-game.sh
	open -g -n -W --env UI_SHOTS_DIR=$(UPROJ)/build/ui-shots-touch $(UPROJ)/build/ui-mac/HollowtideUI.app --args -screen-width 1334 -screen-height 750 -screen-fullscreen 0 -ApplePersistenceIgnoreState YES -touch -uishots -logFile $(ULOGS)/ui-shots-touch.log

# Headless proof that the bridge runs the sim: two game days, counts and tick time in the log.
# Plain compile of the game's C# with dotnet, no Unity window (about a minute). Needs a grant like every heavy run.
# It builds everything as one assembly, so it cannot see asmdef limits and it leaves out UI/Test: an asmdef change,
# anything under UI/Test, or a Bridge change needs a Unity compile instead (make unity-bridge-check).
compile-check: quiet
	$(LOCKED) $(HOME)/.dotnet/dotnet build $(UPROJ)/tools/compile-check/Game/Game.csproj ; s=$$?; $(HOME)/.dotnet/dotnet build-server shutdown > /dev/null; exit $$s   # the compiler server stays alive, also after a failed build, and holds a piped run open (19 Nov: ten minutes waiting on nothing)

# The same code compile, allowed BESIDE a running proof scene or his game (his yes, 20 Nov): a code compile only, like ui-compile.
# Still refused while a Unity editor build or a rules test run is going: those are the heavy things.
compile-light:
	@if pgrep -x Unity > /dev/null || pgrep -f "[t]esthost.dll" > /dev/null; then echo "compile-light refused: a Unity build or a rules test run is going; wait for it"; exit 1; fi
	@$(HOME)/.dotnet/dotnet build $(UPROJ)/tools/compile-check/Game/Game.csproj -v q --nologo 2>&1 | grep -E "error CS|Build succeeded" | sed -E 's/ \[.*//' | sort -u; $(HOME)/.dotnet/dotnet build-server shutdown > /dev/null

unity-bridge-check: quiet
	$(LOCKED) $(UNITY) -batchmode -nographics -quit -projectPath $(UPROJ) -executeMethod Hollowtide.Bridge.Editor.BridgeCheck.Run -logFile $(ULOGS)/bridge-check.log

# The Main scene (shift-world): the sim run drawn by World, with the UI prefab. Web on http://127.0.0.1:8767/
MAIN_WEB_PORT ?= 8767
main-web-build: quiet
	$(LOCKED) $(UNITY) -batchmode -quit -projectPath $(UPROJ) -executeMethod Hollowtide.World.Editor.MainScene.Web -logFile $(ULOGS)/build-main-web.log

main-web-serve:
	python3 -m http.server $(MAIN_WEB_PORT) --bind 127.0.0.1 --directory $(UPROJ)/build/web-main

# The game as a Mac app: Main with the real sim at ring 0, into unity/build/mac/Hollowtide.app
# Pictures of the real models for the UI bar (UI/Resources/Icons); run again when a model changes.
# Refreshes Unity's copy of content/ first (a batch run never does it by itself), both under one lock.
icons: quiet
	$(LOCKED) bash unity/tools/icons.sh $(UNITY) $(UPROJ) $(ULOGS)

mac: quiet content-check
	$(LOCKED) $(MAKE) --no-print-directory mac-steps

# Plays the built app with real mouse clicks. Takes over the cursor: a grant, and nobody on the Mac.
mac-clicks: quiet
	python3 -I unity/tools/wait_idle.py 65 300
	$(LOCKED) python3 -I unity/tools/mac_smoke.py --clicks

# One grant, one run: the build and its smoke test go under one lock.
mac-steps:
	bash unity/tools/sim_guard.sh $(SIM_EXPECT)   # 16 Nov: says the sim it holds; SIM_EXPECT=<commit> refuses any other
	bash unity/tools/last_good.sh keep $(UPROJ)/build/mac
	$(UNITY) -batchmode -quit -projectPath $(UPROJ) -executeMethod Hollowtide.World.Editor.MainScene.Mac -logFile $(ULOGS)/build-mac.log
	python3 -I unity/tools/mac_smoke.py
	bash unity/tools/last_good.sh passed $(UPROJ)/build/mac

# Hidden playtests (no window on screen): the real game in a browser nobody sees, screenshots and a
# log into tmp/playtest/<date-time>-<mode>/. Needs make main-web-build and make main-web-serve.
playtest: quiet
	MAP=$(MAP) $(LOCKED) python3 -I game/tools/playtest.py bot 3 12 15

playtest-admin: quiet
	$(LOCKED) python3 -I game/tools/playtest.py admin

# Open the game on screen. One copy at a time: two copies alive together crashed the Mac on 6 Nov (tools/one-game.sh).
# Opens the NEWEST build, quick (build/mac-mono) or full (build/mac), and says which (13 Nov evening).
play:
	bash tools/one-game.sh
	bash unity/tools/last_good.sh play $(UPROJ)/build/mac $(UPROJ)/build/mac-mono   # 16 Nov: only a build that passed its smoke

# Straight into the jam map, The abbey, on the newest build that passed its smoke (16 Nov).
# The exact build (24 Nov, his "let's have both for now": films and command records). IL2CPP, which computes the same game as headless
# .NET (24 Nov: the brain's night 8 record, 77588 ticks, same end tick and hash), in its own folder unity/build/mac-exact: never his
# quick game (mac-mono), never replacing it. It plays the bots' command records (Replays), which the quick build greys out.
# make exact RECORD=<record id> [SIM=<the record's sim commit>]: builds it (about 5 minutes of Unity) and plays that record to its end.
# make play-exact: opens it, only when it passed its smoke and the record proof.
exact: quiet
	SIDE_DIR=mac-exact SIDE_METHOD=MacExact PARADE_REPLAY=$(RECORD) $(LOCKED) bash unity/tools/pass_side.sh $(or $(SIM),HEAD) record
	bash unity/tools/last_good.sh passed $(UPROJ)/build/mac-exact "quick and record-exact"
play-exact:
	bash tools/one-game.sh
	@test -f $(UPROJ)/build/mac-exact/smoke-passed.txt || { echo "no exact build that passed its proof yet: make exact RECORD=<id>"; exit 2; }
	@echo "opening the exact build: $$(tail -1 $(UPROJ)/build/mac-exact/smoke-passed.txt)"
	open -n $(UPROJ)/build/mac-exact/Hollowtide.app

play-abbey:
	bash tools/one-game.sh
	PLAY_ARGS="-map maps/abbey" bash unity/tools/last_good.sh play $(UPROJ)/build/mac $(UPROJ)/build/mac-mono

# The Range (19 Nov): his tower balancing map. One lane per monster kind, three lanes each, endless building and ammo.
play-range:
	bash tools/one-game.sh
	PLAY_ARGS="-map maps/range" bash unity/tools/last_good.sh play $(UPROJ)/build/mac $(UPROJ)/build/mac-mono

# Any map by name, for the map designer page (18 Nov): make play-map MAP=my-map
play-map:
	bash tools/one-game.sh
	PLAY_ARGS="-map maps/$(MAP)" bash unity/tools/last_good.sh play $(UPROJ)/build/mac $(UPROJ)/build/mac-mono

play-valley:
	bash tools/one-game.sh
	open -n $(UPROJ)/build/mac/Hollowtide.app --args -map maps/valley.json

# Golden belt test from a play log. Bless once: make belt-golden LOG=<log> NAME=<name> BLESS=1
# Check later: make belt-golden LOG=<log> NAME=<name>  (fails naming the storehouse, item and minute that drift)
belt-golden:
	$(HEADLESS) -- belt-golden $(LOG) $(NAME) $(if $(BLESS),--bless,)

# The last version Yassine accepted (copied by shift-game-design when he says keep this one).
play-accepted:
	bash tools/one-game.sh
	open -n $(UPROJ)/build/mac-accepted/Hollowtide.app

# The game on a phone: web build, then the phone page, the films and the upload to Cloudflare Pages (project hollowtide).
# No passphrase since 4 Nov (his call: the address is not guessable and the page is noindex). Check: game/tools/phone_shot.py.
web-deploy: main-web-build
	$(LOCK_ONLY) python3 -I game/tools/web_deploy.py

# FTT-533: the jam upload for itch.io. Zips what is inside unity/build/web (index.html at the top of the zip, as itch wants),
# without _headers (a Cloudflare only file). Run after make web-deploy, which fills unity/build/web. Output: tmp/itch/feed-the-towers-web.zip
ITCH_ZIP := $(CURDIR)/tmp/itch/feed-the-towers-web.zip
itch-zip:
	test -f $(UPROJ)/build/web/index.html || { echo "no web build in unity/build/web; run make web-deploy first"; exit 1; }
	python3 -I game/tools/itch_zip.py $(UPROJ)/build/web $(ITCH_ZIP)   # 1 Dec: the data file whole, no joining script (game/tools/itch_zip.py)

# FTT-533: sends the itch zip to the jam page with butler (itch's own upload tool), channel "html5". Login once by hand: butler login.
# A later push replaces the same file on the page, so "played in the browser" stays ticked. Never makes the page public.
BUTLER ?= $(HOME)/.local/bin/butler-itch/butler
ITCH_GAME ?= yassinesama/feed-the-towers
ITCH_TARGET ?= $(ITCH_GAME):html5
# Each upload is labelled on itch with the commit its build was made from: built-from.txt in the build (game/tools/build_commit.sh),
# or ITCH_WEB_VERSION=<commit> by hand. No commit, no push: an unlabelled build cannot be told apart later.
ITCH_WEB_VERSION ?= $(shell bash game/tools/build_commit.sh $(UPROJ)/build/web/built-from.txt)
itch-push: itch-zip
	@test -n "$(ITCH_WEB_VERSION)" || { echo "no commit for the web build: no unity/build/web/built-from.txt; pass ITCH_WEB_VERSION=<commit>"; exit 1; }
	$(BUTLER) push $(ITCH_ZIP) $(ITCH_TARGET) --userversion $(ITCH_WEB_VERSION)
	$(BUTLER) status $(ITCH_TARGET)

# FTT-533: the downloadable games on the same itch page (Mac and Windows), beside the browser one. itch-desktop stages them
# in tmp/itch/mac and tmp/itch/windows (FeedTheTowers name, a how-to-open note, no Unity debug folders); itch-desktop-push sends
# them with butler, channels "mac" and "windows". A missing build is skipped. ITCH_WIN_DIR is the folder of a Windows build.
ITCH_MAC_APP ?= $(UPROJ)/build/mac-mono/Hollowtide.app
ITCH_WIN_DIR ?= $(UPROJ)/build/win
ITCH_DESKTOP := $(CURDIR)/tmp/itch/desktop
itch-desktop:
	bash game/tools/itch_desktop.sh stage $(ITCH_MAC_APP) $(ITCH_WIN_DIR) $(ITCH_DESKTOP)
itch-desktop-push: itch-desktop
	bash game/tools/itch_desktop.sh push $(ITCH_DESKTOP) $(BUTLER) $(ITCH_GAME)

# Live balance page from content: docs/balance.html. Rerun after any content change.
balance:
	python3 -I -B content/balance_page.py

# The economy and level pages (docs/economy.html, docs/level-design.html) from their scripts in content/.
pages:
	python3 -I -B content/economy_page.py
	python3 -I -B content/level_page.py

# Watch a sim test on screen: the test's command log (written by make sim-check for watchable tests) replayed in the app.
# make watch TEST=NoSideJoin   (file sim-tests/out/watch/<TEST>.jsonl, written by the test run); REPLAY=<path> for any run log.
TEST ?=
REPLAY ?= $(CURDIR)/sim-tests/out/watch/$(TEST).jsonl
watch:
	test -f "$(REPLAY)" || { echo "no replay at $(REPLAY); run make sim-check first or pass REPLAY=<file>"; exit 1; }
	bash tools/one-game.sh
	open -n $(UPROJ)/build/mac/Hollowtide.app --args -replay "$(REPLAY)" -ApplePersistenceIgnoreState YES

# Build the web version into unity/build/web.
unity-web-build: quiet
	$(LOCKED) $(UNITY) -batchmode -quit -projectPath $(UPROJ) -executeMethod Hollowtide.Editor.Build.Web -logFile $(ULOGS)/build-web.log

# Serve the Unity web build on http://127.0.0.1:$(UNITY_WEB_PORT)/
unity-web-serve:
	python3 -m http.server $(UNITY_WEB_PORT) --bind 127.0.0.1 --directory $(UPROJ)/build/web

# Hidden screenshots of a running web build, no window on screen: make web-shot URL="http://127.0.0.1:8765/index.html?view=3&night=1" OUT=/tmp/shot.png
# view: 1 field, 2 ring, 3 mage lane, 4 archer lane. night=1 starts at night. zoom=8 sets the camera distance.
web-shot:
	python3 -I game/tools/web_shot.py "$(URL)" $(OUT) 8 6 0.15

# Serve the design review pages on http://127.0.0.1:8790/review/
docs-serve:
	python3 -m http.server 8790 --bind 127.0.0.1 --directory $(CURDIR)/docs

# The abbey wave designer on http://127.0.0.1:8795/ (shift-sound): place enemy cards per night and rift, Save writes content/maps/abbey-waves-design.json
waves:
	python3 docs/tools/wavedesign/serve.py 8795

# Live numbers (FTT-356, his yes on FTT-344): commit a change in content/, then this checks the rows and puts them online at the address in
# content/live.json (Cloudflare Pages project hollowtide-live). Players get them at their next page load, no build. ARGS=--no-upload to try.
# One line per publish in docs/live-rows-published.jsonl. Test: python3 -I game/tools/tests/test_live_publish.py
live-publish:
	python3 -I game/tools/live_publish.py $(ARGS)

# Put the review pages online for the phone (Cloudflare Pages project hollowtide-docs); the list of pages is in the script.
docs-deploy:
	python3 -I docs/tools/docs_deploy.py

# dotnet is not on PATH on this Mac.
DOTNET ?= /Users/yassineboujida/.dotnet/dotnet

# Copy the pure sim source into the Unity project, from a COMMIT, never from the working tree (a half written
# sim once reached a Unity build mid-edit and three builds were refused). SIM_REF picks the commit, default HEAD.
# Only shift-world runs it, right before a build, with the hash shift-sim announced. The copy is gitignored.
SIM_REF ?= HEAD
sim-sync:
	mkdir -p unity/Assets/Hollowtide/Bridge/Sim unity/Temp/sim-sync
	find unity/Temp/sim-sync -mindepth 1 -delete
	git archive $(SIM_REF) sim/Core sim/Game $$(git ls-tree -d --name-only $(SIM_REF) sim/View) | tar -x -C unity/Temp/sim-sync --strip-components=1
	rsync -a --delete --exclude bin --exclude obj --exclude .build --exclude .gitignore --exclude "*.csproj" --exclude "*.meta" unity/Temp/sim-sync/Core unity/Temp/sim-sync/Game unity/Assets/Hollowtide/Bridge/Sim/
	if [ -d unity/Temp/sim-sync/View ]; then rsync -a --delete --exclude bin --exclude obj --exclude .build --exclude .gitignore --exclude "*.csproj" --exclude "*.meta" unity/Temp/sim-sync/View unity/Assets/Hollowtide/Bridge/Sim/; fi
	git rev-parse --short $(SIM_REF) > unity/Assets/Hollowtide/Bridge/Sim/SYNCED_FROM
	bash unity/tools/sim_stamp.sh

# Build and test the sim. It no longer copies into Unity: commit, then tell the hash; shift-world syncs it.
# 23 Nov (core's rules test run overlapped a Unity build at 20:00; CLAUDE.md: never both at once): every rules test target holds the
# build lock, so the queue keeps a test run and a build apart. make sim-test ARGS='--filter "..."' for any other set.
sim-check:
	$(LOCK_ONLY) $(GUARD) caffeinate -i $(DOTNET) test Hollowtide.sln

# Never beside his game (26 Nov): waits while it is open, and stops the tests if it opens during the run (exit 75, run again).
sim-test:
	@$(call tested_trx,rules tests (make sim-test),$(LOCK_ONLY) $(GUARD) caffeinate -i $(DOTNET) test sim-tests -c Release $(TRX_TO) $(ARGS))

# His call 28 Nov (FTT-434): the longest rules tests are turned off ([OffFact], [OffTheory] in sim-tests/Off.cs), skipped by every run.
# This runs only them, by hand.
sim-test-off:
	@$(call tested_trx,rules tests turned off (make sim-test-off),HT_TESTS_OFF=1 $(LOCK_ONLY) $(GUARD) caffeinate -i $(DOTNET) test sim-tests -c Release $(TRX_TO) --filter "Suite=Off")

# FTT-449: every test run adds one row per test to tmp/test-history.sqlite (docs/tools/test_history/; make test-history asks it).
# tested_trx <family>,<command holding $(TRX_TO)>: the command writes its results file into a fresh folder, the recorder reads it,
# and the command's own exit code is kept. Family names carry no comma (make's call splits on it).
RECORD_TESTS := python3 -I docs/tools/test_history/record.py
TRX_TO = --logger trx --results-directory "$$d"
tested_trx = d=$$($(RECORD_TESTS) dir); $(2); rc=$$?; $(RECORD_TESTS) trx "$$d" --family "$(1)"; [ $$rc = 0 ]

# The fast set, before every sim commit (about 1 min 20 s): everything but the tests marked speed=slow.
sim-fast:
	@h=$$($(TESTS_STAMP) sim tree-hash); \
	$(call tested_trx,rules tests fast (make sim-fast),$(LOCK_ONLY) $(GUARD) caffeinate -i $(DOTNET) test sim-tests $(TRX_TO) --filter "speed!=slow") || exit 1; \
	$(call stamp_if_same,sim,$$h,sim sim-tests content)

# The content gate (19 Nov, shift-audit): the rules tests read a frozen copy of the content, so this runs the same tests on the LIVE
# content folder. Content runs it before landing a change to rows or maps; a red here is the content's, not the code's.
# After a content change that is meant: python3 -I docs/tools/architecture/freeze_content.py, then the golden files (see that script).
sim-on-live-content:
	@$(call tested_trx,rules tests on the live content,$(LOCK_ONLY) $(GUARD) bash docs/tools/architecture/live_content_test.sh HEAD $(TRX_TO) --filter "Suite!=Regression")   # 23 Nov: the last commit's rules code, the tree's content

# shift-ui's plain dotnet checks (no Unity, no build): every building's ghost arrows against the sim's sockets.
ui-check:
	@h=$$($(TESTS_STAMP) ui tree-hash); \
	$(call tested_trx,screen tests (make ui-check),$(DOTNET) test "unity/Assets/Hollowtide/UI/Check~/Hollowtide.UI.Check.csproj" $(TRX_TO)) || exit 1; \
	$(call stamp_if_same,ui,$$h,UI and Bridge and sim and content)

# shift-ui's compile of UI/Scripts and UI/Test against Unity's dlls (no Unity run, about 30 s): run before every "ready for a cycle".
ui-compile:
	$(DOTNET) build "unity/Assets/Hollowtide/UI/Compile~/UiTest/UiTest.csproj"
	$(DOTNET) build-server shutdown

# Play the first map headless with the bot, twice, and compare the hashes. The sim without Unity.
headless:
	$(HEADLESS)

# Replay a run log from the Mac app (~/Library/Logs/hollowtide/runs/<date>-<map>.jsonl): every command at its tick, refusals,
# belts with what each feeds, forks, buildings, hash. The way to reproduce a bug Yassine met in his own game.
# NIGHTS=<file> (FTT-343): the game's night count on from tick 0, one JSON line per night into that file (fight's calculator reads it).
replay:
	$(if $(NIGHTS),REPLAY_NIGHTS=$(abspath $(NIGHTS)),) $(HEADLESS) -- replay $(FILE)

# The calculator before and after his game (FTT-342, content/economy_grade.py), one page per map in docs/balance/<map>.html.
# make predict MAP=abbey [RUN=<his last game on that map>.jsonl]: each night's towers needed, wood and stone, what breaks first.
# make grade RUN=~/Library/Logs/hollowtide/runs/<game>.jsonl: his game replayed from his own saves (REPLAY_RESYNC=1), what each night did
# into tmp/grade/<game>.nights.jsonl, then said against happened, a verdict a night, on the page. A game on a committed build only:
# one written on uncommitted content (+dirty in its first line) neither replays the same nor loads its saves.
.PHONY: predict grade
predict:
	python3 -I content/economy_grade.py predict --map $(or $(MAP),abbey) $(if $(RUN),--run $(RUN),) --page
grade:
	@mkdir -p tmp/grade
	REPLAY_RESYNC=1 REPLAY_NIGHTS=$(abspath tmp/grade/$(notdir $(basename $(RUN))).nights.jsonl) $(HEADLESS) -- replay $(RUN) > /dev/null
	python3 -I content/economy_grade.py grade --run $(RUN) --nights tmp/grade/$(notdir $(basename $(RUN))).nights.jsonl --page

# Bug sieve: replays every run log in ~/Library/Logs/hollowtide/runs (or FOLDER=) on today's sim and prints the most common refusals and stuck belts.
FOLDER ?=
sieve:
	$(HEADLESS) -- sieve $(FOLDER)

# Tower sight (rules 95), one JSON object on stdout: every tower (place, reach, reach from high ground), every wall, and for each point of the
# monsters' roads (or POINTS=<json of [[x,y],...]>) the towers that see it and those that have it in reach behind a wall. MAP=abbey, BASE=
# content/his-bases/n1.json to lay one of his saved bases on it. Example: make sight MAP=abbey BASE=content/his-bases/n1.json > sight.json
MAP ?= abbey
BASE ?=
POINTS ?=
sight:
	@$(DOTNET) build -c Release tools/headless -v q > /dev/null   # built first and quietly: stdout carries the JSON only
	@$(DOTNET) run --no-build -c Release --project tools/headless -- sight --map $(MAP) $(if $(BASE),--base $(BASE),) $(if $(POINTS),--points $(POINTS),)

# Code health, before every commit (19 Nov, shift-audit; no Unity, no dotnet, about 15 s). Prints one line when all is well, else one
# line per problem, 12 at most: a structure count that ROSE (kind names typed in code, copied blocks, hard functions: these only go down),
# or the record of special cases changed. Rules and the list of counts: docs/tools/architecture/target_suite.py.
health:
	@python3 -I docs/tools/architecture/health.py

# The same, then the safety net tests with coverage (dotnet, heavy: the quiet gate first, never while a Unity build runs).
health-full: quiet
	@caffeinate -i python3 -I docs/tools/architecture/health.py --full

# Is every monster, building, unit and item complete (icon, values, something that draws it, its cast row, a map that sends it)?
# The list of what a thing must have is ONE file, docs/tools/architecture/things.schema.json; the commit gate runs this check.
things:
	@python3 -I docs/tools/architecture/things_check.py

# The checklist of one thing, yes or NO per line: how to add a new monster. make thing ID=bone_clogger
ID ?=
thing:
	@python3 -I docs/tools/architecture/things_check.py --id $(ID)

# A monster as ONE folder (its row, look, pose table, icon, model): take it out, or put a folder in. No code change either way.
# make thing-export ID=bone_clogger   writes packs/hollowtide/things/enemies/bone_clogger
# make thing-import DIR=<folder> [AS=<new id>]   writes each part to its home (under a new id with AS); then make thing ID=<id> says what is still missing
DIR ?=
thing-export:
	@python3 -I docs/tools/architecture/pack.py export $(ID)
thing-import:
	@python3 -I docs/tools/architecture/pack.py import $(DIR) $(if $(AS),--as $(AS))

# The add-to-game recipe proven on a copy of the data (the game is not touched): a throwaway monster comes in as a folder, a throwaway
# building as a row; prints each checklist before and after what it asked for is filled.
recipe:
	@python3 -I docs/tools/architecture/pack.py recipe

# The data model drawing (docs/data-model.md, Mermaid): drawn again only when the data's shape changed; the commit gate refuses a stale one.
# PATHS="<the paths of your git commit -- ...>": drawn from the last commit plus those paths only, not from other sessions' staged files.
data-model:
	@python3 -I docs/tools/architecture/data_model.py $(if $(PATHS),--only $(PATHS))

# The moving pieces drawing (docs/flow.d2 -> docs/flow.html). Edit the .d2 in the same pass as any change to a tool, a check, a
# data file or a part of the game; then run this and open the page.
# The bots that play the nights (21 Nov, his ask): the strong, average and lazy plan bots play the abbey once each with the film on,
# make bots-films BEST_WORST=10: each bot plays seeds 1 to 10 and only its best and worst game are filmed.
# their films go into his app's Replays menu (films play on any build), their bases at each dusk into tools/headless/out/bots-films/bases.
bots-films: quiet
	$(HEADLESS) -- plan-films --bots strong=tools/headless/bots/strong.json,average=tools/headless/bots/average.json,lazy=tools/headless/bots/lazy.json $(if $(BEST_WORST),--seeds 1-$(BEST_WORST),--seed 1) $(if $(NIGHTS),--nights $(NIGHTS),)
	bash unity/tools/install_films.sh tools/headless/out/bots-films/films

# The strong bot's base search (21 Nov): make bots-search RESUME=<run> OUT=<run> [MINUTES=9]; its best plan is out/<run>/best.json.
# The rules bot's dials (22 Nov): make bots-search START=tools/headless/bots/rules.json OUT=<run> [MAP=abbey,valley: one score over every map].
bots-search: quiet
	$(HEADLESS) -- plan-search $(if $(START),--start $(START),--resume $(RESUME)) $(if $(MAP),--map $(MAP),) --out $(OUT) --minutes $(or $(MINUTES),9) --generations 500 --children 24 --keep 8 --seeds 1-$(or $(SEEDS),2) $(if $(RNG),--rng $(RNG),) $(if $(STONE),--stone-seeds $(STONE),) $(if $(NIGHTS),--nights $(NIGHTS),)

# The sense rules at each dusk for the three plan bots and any old bot named in OLD (make bots-sense OLD=newcomer,planner).
bots-sense: quiet
	$(HEADLESS) -- sense --bots strong=tools/headless/bots/strong.json,average=tools/headless/bots/average.json,lazy=tools/headless/bots/lazy.json$(if $(OLD),$(comma)$(OLD),) --seeds 1-2

# His bot concepts (22 Nov, DESIGN.md: "test the gameplay for someone who doesn't understand a certain concept"): the bot as its file says,
# then with each concept off in turn (or only CONCEPT=), the nights held with and without it, and each concept's test (acts with it on, never off).
# make bots-concepts [PLAN=tools/headless/bots/lane.json] [CONCEPT=upgrade] [SEEDS=4] [NIGHTS=7] [MAP=abbey] [JSON=<data file for the page>]
bots-concepts: quiet
	$(HEADLESS) -- plan-concepts --plan $(or $(PLAN),tools/headless/bots/lane.json) $(if $(CONCEPT),--concept $(CONCEPT),) --seeds 1-$(or $(SEEDS),4) $(if $(NIGHTS),--nights $(NIGHTS),) $(if $(MAP),--map $(MAP),) $(if $(JSON),--json $(JSON),)

# His concepts page (23 Nov, card concepts-page): make bots-concepts-page [PLAN=...] writes docs/bot-concepts.html from one bots-concepts run
# (each concept: what it is, how it is made, its decisions in a real game, what it earned per building, the nights lost without it).
bots-concepts-page:
	$(MAKE) bots-concepts PLAN=$(or $(PLAN),tools/headless/bots/lane.json) SEEDS=$(or $(SEEDS),4) NIGHTS=$(or $(NIGHTS),5) JSON=$(CURDIR)/tmp/bot-concepts.json
	python3 -I tools/headless/concepts_page.py tmp/bot-concepts.json docs/bot-concepts.html

# 23 Nov (his ask: "quick fixes for the bots so we can iterate quicker"): the bots' fast lane. Both hold the build lock as a light run
# (unity/tools/with-lock.sh --light): it may run beside the learners' chunks instead of queueing behind them, never ahead of a build, a
# test run or the push already waiting, and it is stopped after 5 minutes. No quiet gate (the learners' games always look busy).
# make bots-build: builds tools/headless (one build at a time beside the learners, unity/tools/build-step.sh).
# make bots-quick PLAN=<plan> [SEED=1] [NIGHTS=3] [MAP=...] [WHY=1]: one short test game on that build (no rebuild).
bots-build:
	$(LOCK_ONLY) --light bash unity/tools/build-step.sh $(DOTNET) build -c Release tools/headless -v q -nologo
# The bot guard (FTT-198): the reference brain on 48 seeds to night 12, BASE against AFTER (a commit, or a side folder with FILES="..." and
# TAG=name), each on its own pinned files, refused when both sides played the same program. [STAGE=4] [STAGE_AFTER=] [FRESH=1]
# make bots-guard BASE=<commit> AFTER=<commit or folder> [TAG=name FILES="paths"]. Each side holds the lock through its make target.
bots-guard:
	bash tools/headless/guard.sh $(BASE) $(AFTER) $(TAG)
# The bot tests (23 Nov, his rule for each concept fault: a small copy of the situation, failing before the fix): make bots-test [ONLY=name]
# 24 Nov (design: the script sessions' commits starved behind the trainer): a whole pass (no ONLY) leaves a stamp named by the hash of every
# file of tools/headless, sim and content, when none changed during the run (docs/tools/architecture/bots_stamp.sh). The commit gate
# lets a commit whose own files hash the same through with no run and no lock: test first, then commit.
BOTS_STAMP := bash docs/tools/architecture/bots_stamp.sh
# The one test stamp for every area (FTT-448): ui-check and sim-fast leave one too when they pass, so the commit gate lets a commit of
# exactly those files through with no run. stamp_if_same <area>,<hash before the run>,<folders in words>.
TESTS_STAMP := bash docs/tools/architecture/tests_stamp.sh
stamp_if_same = if [ "$$($(TESTS_STAMP) $(1) tree-hash)" = "$(2)" ]; then $(TESTS_STAMP) $(1) write $(2) "make on the folder" && echo "$(1) stamp: $(2) written; a commit of exactly these files ($(3) as in the folder now) passes the gate with no run"; else echo "$(1) stamp: not written, a file of $(3) changed during the run"; fi
bots-test:
	@h=$$($(BOTS_STAMP) tree-hash); \
	$(MAKE) --no-print-directory bots-build || exit 1; \
	set -o pipefail; o=$$($(RECORD_TESTS) dir)/bots.txt; \
	$(LOCK_ONLY) --light $(DOTNET) run -c Release --no-build --project tools/headless -- bot-tests $(if $(ONLY),--only $(ONLY),) | tee "$$o"; rc=$$?; \
	$(RECORD_TESTS) bots "$$o" --family "bot tests (make bots-test)"; [ $$rc = 0 ] || exit 1; \
	if [ -n "$(ONLY)" ]; then echo "bots stamp: none for a part of the tests (ONLY)"; \
	elif [ "$$($(BOTS_STAMP) tree-hash)" = "$$h" ]; then $(BOTS_STAMP) write $$h "make bots-test on the folder" && echo "bots stamp: $$h written; a commit of exactly these files (tools/headless, sim, content as in the folder now) passes the gate with no run"; \
	else echo "bots stamp: not written, a file under tools/headless, sim or content changed during the run"; fi
# Where a need's script would build, in order, on a map at its start (23 Nov, his "show me on the map where the lumber jack are going to be built"):
# make bots-where [NEED=need:income] [MAP=abbey] writes docs/bots/where-<need>-<map>.png
bots-where: bots-build
	$(LOCK_ONLY) --light $(DOTNET) run -c Release --no-build --project tools/headless -- where --need $(or $(NEED),need:income) --map $(or $(MAP),abbey) --json $(CURDIR)/tmp/where.json
	mkdir -p docs/bots
	python3 -I tools/headless/where_picture.py tmp/where.json docs/bots/where-$(subst need:,,$(or $(NEED),need:income))-$(or $(MAP),abbey).png
bots-quick:
	$(LOCK_ONLY) --light $(DOTNET) run -c Release --no-build --project tools/headless -- plan-play --plan $(PLAN) $(if $(MAP),--map $(MAP),) --seeds $(or $(SEED),1) --nights $(or $(NIGHTS),3) $(if $(WHY),--why,)

# One plan bot's games, night by night: make bots-play PLAN=tools/headless/bots/strong.json [LOG=1] [WHY=1: sense, empty towers, hero, breaches] [SEED=1 TRACE=4: every 5 s of nights 1 to 4] [SEED=1 MOMENTS=<dir> NIGHT=4: the board every 5 s of that night, for bot_why_shots.py]
bots-play: quiet
	$(HEADLESS) -- plan-play --plan $(PLAN) $(if $(MAP),--map $(MAP),) --seeds $(or $(SEED),1-$(or $(SEEDS),2)) $(if $(LOG),--log --skips,) $(if $(WHY),--why,) $(if $(TRACE),--trace $(TRACE),) $(if $(MOMENTS),--moments $(MOMENTS) --moment-night $(or $(NIGHT),4),) $(if $(NIGHTS),--nights $(NIGHTS),)

# One night on a set base (22 Nov, card enemy-stuck): make style-night LAYOUT=<base.json> WAVE=<wave.json> [MAPFILE=content/maps/abbey.json] [RULES=96] [FILM=<folder>]
# FILM writes the night as a film plus index.json for his Replays; the last line is the rules' stuck watch ("stuck: none" is right).
# 27 Nov (FTT-333): STYLE_BARRACKS=max|<n> lays barracks and rolls the day until their garrisons are made, STYLE_FISH=<fish a minute in all, default 40>
# feeds them, STYLE_NO_TOWERS=1 lays the base with no tower; a "balance:" line gives the life taken off by soldiers, towers and hero and the fire at the end.
# Example: STYLE_BARRACKS=max make style-night LAYOUT=content/his-bases-priced/n5.json WAVE=<wave.json>
# His base at every dusk of one of his games (his game replayed on today's rules), one JSON line per dusk (towers, walls, belts, camps, pile), and a picture of each:
# make his-bases RUN=~/Library/Logs/hollowtide/runs/<game>.jsonl [OUT=tmp/his-bases/<game>]
his-bases: quiet
	@mkdir -p $(or $(OUT),tmp/his-bases/$(notdir $(basename $(RUN))))
	REPLAY_BASES=$(abspath $(or $(OUT),tmp/his-bases/$(notdir $(basename $(RUN)))))/bases.jsonl $(HEADLESS) -- replay $(RUN) > /dev/null
	python3 -I tools/headless/his_base_shots.py $(or $(OUT),tmp/his-bases/$(notdir $(basename $(RUN))))/bases.jsonl

style-night: quiet
	$(HEADLESS) -- style-night $(or $(MAPFILE),content/maps/abbey.json) $(LAYOUT) $(WAVE) --content content $(if $(RULES),--rules $(RULES),) $(if $(FILM),--film $(FILM),)

flow:
	@python3 -I docs/tools/flow.py

# Throwaway output (pictures, captures, logs) outside tmp/: his rule of 21 Nov, every tool writes it under tmp/ (git ignores it).
tidy:
	@python3 -I docs/tools/tidy_check.py
	@echo file:///Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/flow.html

# FTT-433: the ruler for every test speed step (docs/design/test-speed.md). Reads logs only, takes no lock, runs nothing.
# Window: the last 24 h, or FROM=2026-11-27T15:51 TO=2026-11-28T12:27; TRX=<file.trx> adds one rules run's tail and longest tests;
# with CLASS_TIMES=1 it also writes sim-tests/fixtures/class-times.txt from that run, the order the rules test classes start in (FTT-434).
test-times:
	@python3 -I tools/test_times/main.py $(if $(FROM),--from $(FROM),) $(if $(TO),--to $(TO),) $(if $(TRX),--trx $(TRX),) $(if $(CLASS_TIMES),--class-times,)

# FTT-449: which tests fail, when, on what commit and run by whom; which never fail and what they cost. Reads tmp/test-history.sqlite
# (filled by every make test run, and by a sweep of the proof scene and commit gate logs). ARGS='--failed [--since D] [--until D]',
# '--never-failed --since 2026-11-20', '--test <part of a name>'; no ARGS: what is recorded and the last 7 days' failures.
test-history:
	@python3 -I docs/tools/test_history/report.py $(ARGS)
# Its tests: a scratch red test reaches --failed with its commit and first line, the readers, no double count (plain python).
test-history-test:
	@python3 -I docs/tools/test_history/test_history_test.py

# The details behind a short health report: every count with its top files.
health-why:
	@python3 -I docs/tools/architecture/target_suite.py --tools --why

# The tests of the commit gate's rename check (a renamed thing's id is not a stale text; a sentence with the old name is). Plain python.
rename-test:
	@python3 -I docs/tools/architecture/rename_test.py

# The small files rule (FTT-415): the tests of big_files.py, and the commit gate red on a new big file then green once it is split.
big-files-test:
	@python3 -I docs/tools/architecture/big_files_test.py
# The belt door rule (FTT-503, his "one door per good"): one entry side per input good, never the exit side. Plain python.
belt-ports-test:
	@python3 -I docs/tools/architecture/belt_ports_test.py
big-files-proof:
	@bash docs/tools/architecture/big_files_gate_proof.sh

# Commits since SINCE that touched more than one owner's folders (CONTRACT.md section 1); run before a push.
SINCE ?= 2026-11-03
owner-check:
	bash tools/owner-check.sh . $(SINCE)

# The week one benchmark: 2000 runners, 3000 projectiles, 40 towers, prints ms per tick, p99, GC count, hash twice.
bench:
	$(HEADLESS) -- bench

# The boss bench: each boss alone against a basic base (wood palisade, two arrow towers) and a late base
# (stone walls, frost and tesla towers), headless, prints time to the core broken or the boss dead. BOSS_TRACE=1 prints the boss every 10 s.
bosses:
	$(HEADLESS) -- bosses

# The difficulty bench: the generic bot plays each map through night 9 and reports the core per night.
enemy-sweep:
	$(HEADLESS) -- enemy-sweep

colossus-sweep:
	$(HEADLESS) -- colossus-sweep

difficulty:
	$(HEADLESS) -- difficulty

# Headless proofs by numbers: plays the parade scenes on the test maps with no window and fails on any check.
parade: quiet
	$(LOCKED) bash unity/tools/parade.sh

# The scripted beginner: a bot that only does what the screen texts point to, for the first nights. Report in unity/build/newcomer.
ui-newcomer: quiet
	$(DOTNET) run -c Release --project "unity/Assets/Hollowtide/UI/Newcomer~/Newcomer.csproj" -- --seed 7 --nights 4

# The scripted beginner on the two guided games: does only what each step shows. Report in unity/build/newcomer/guided-report.txt.
# NEWCOMER_ARGS: more bench options, e.g. --content <dir> for a chapter content has not committed yet (19 Nov). Always through
# this target, so the quiet gate stops the run before anything starts; never call dotnet run on the bench directly.
ui-newcomer-guided: quiet
	$(DOTNET) run -c Release --project "unity/Assets/Hollowtide/UI/Newcomer~/Newcomer.csproj" -- --guided --seed 7 $(NEWCOMER_ARGS)

# FTT-521: the scripted beginner plays the abbey tutorial ("tutorial" in content/tutorial.json) step by step on seeds 7, 8, 9, doing only
# what each step asks; red when any step does not pass by its own check. One line per step (id, seconds) in unity/build/newcomer/guided-report.txt,
# the played games as command files beside it (guided-run-tutorial-seed<N>.jsonl, the app plays one with -replay <file>). Holds the bot lock.
tutorial-bot: quiet
	$(LOCK_ONLY) $(DOTNET) run -c Release --project "unity/Assets/Hollowtide/UI/Newcomer~/Newcomer.csproj" -- --guided --seed 7 $(NEWCOMER_ARGS)

# The old Mono player, built beside the normal one (build/mac-mono), only to compare engines. The normal game (make mac) is IL2CPP since 13 Nov: same results as the tournament.
mac-mono: quiet
	$(LOCKED) $(UNITY) -batchmode -quit -projectPath $(UPROJ) -executeMethod Hollowtide.World.Editor.MainScene.MacMono -logFile $(ULOGS)/build-mac-mono.log

# The Windows download for itch (1 Dec): the 64 bit Windows player into unity/build/win, which make itch-desktop stages.
win-build: quiet
	$(LOCKED) $(UNITY) -batchmode -quit -projectPath $(UPROJ) -buildTarget Win64 -executeMethod Hollowtide.World.Editor.MainScene.Win -logFile $(ULOGS)/build-win.log

# Quick iteration (Yassine, 13 Nov evening): the fast Mono build for trying changes. Tournament replays are greyed in it;
# the IL2CPP build (make mac) is made only when replays matter. Same window settings as the normal game.
.PHONY: quick quick-steps play-quick
# The build and its smoke under one lock, like make mac: starts hidden, plays the parade in a small muted window, writes and
# reloads a save (-savecheck), and puts his window settings back after. A failed smoke means the build is not handed over.
quick: quiet
	$(LOCKED) $(MAKE) --no-print-directory quick-steps

quick-steps:
	bash unity/tools/sim_guard.sh $(SIM_EXPECT)   # 16 Nov: says the sim it holds; SIM_EXPECT=<commit> refuses any other
	bash unity/tools/last_good.sh keep $(UPROJ)/build/mac-mono
	$(UNITY) -batchmode -quit -projectPath $(UPROJ) -executeMethod Hollowtide.World.Editor.MainScene.MacMono -logFile $(ULOGS)/build-mac-mono.log
	python3 -I unity/tools/mac_smoke.py --quick $(UPROJ)/build/mac-mono/Hollowtide.app
	bash unity/tools/last_good.sh passed $(UPROJ)/build/mac-mono quick

# The whole proof with every pictured scene (18 Nov: quick is the default, full only when design asks, before a build is
# shared or about once a day).
.PHONY: full full-steps
full: quiet
	$(LOCKED) $(MAKE) --no-print-directory full-steps

full-steps:
	bash unity/tools/sim_guard.sh $(SIM_EXPECT)
	bash unity/tools/last_good.sh keep $(UPROJ)/build/mac-mono
	$(UNITY) -batchmode -quit -projectPath $(UPROJ) -executeMethod Hollowtide.World.Editor.MainScene.MacMono -logFile $(ULOGS)/build-mac-mono.log
	python3 -I unity/tools/mac_smoke.py $(UPROJ)/build/mac-mono/Hollowtide.app
	bash unity/tools/last_good.sh passed $(UPROJ)/build/mac-mono full

play-quick:
	bash tools/one-game.sh
	bash unity/tools/last_good.sh play $(UPROJ)/build/mac-mono


# The full build (IL2CPP, with replays), whichever is newer.
# Watch the scripted mouse replay Yassine's belt examples one by one, slowly, with a caption and PASS or FAIL (world's
# parade scene "watchbuilds"). Windowed and muted.
.PHONY: watch-builds
watch-builds:
	bash tools/one-game.sh
	open -n $(UPROJ)/build/mac-mono/Hollowtide.app --args -mute -screen-fullscreen 0 -screen-width 1600 -screen-height 1000 -map maps/valley -parade watchbuilds

# Performance dashboard from the game's own measurements (one <run>.perf.jsonl beside each run log). Pages land in docs/perf.
# perf-latest: the newest run. perf-watch: redraws every 10 s during a game. perf-compare: the last two runs side by side.
# perf-dashboard RUN=<file> [RUN2=<file>]: chosen runs.
.PHONY: perf-latest perf-watch perf-compare perf-dashboard
perf-latest:
	python3 tools/perf/dashboard.py latest
	open docs/perf/index.html
perf-watch:
	python3 tools/perf/dashboard.py latest --watch 10
perf-compare:
	python3 tools/perf/dashboard.py latest latest-2
	open docs/perf/index.html
perf-dashboard:
	python3 tools/perf/dashboard.py $(RUN) $(RUN2)

# Measured runs in the real app, full screen and muted, starting from Yassine's slow winter game (14 Nov). Each waits for a
# key before its 5 measured minutes, closes itself, then build the page with make perf-latest.
# perf-replay: his game as it was. perf-stress: his last night's wave doubled, enemy cap raised to 4500.
.PHONY: perf-replay perf-stress perf-resume perf-switches perf-quick
# perf-resume SAVE=<save .txt with its .state beside it>: loads a copy of a save of this same version (his own slot is never
# touched) and plays 5 measured minutes.
perf-resume:
	bash tools/one-game.sh
	open -n $(UPROJ)/build/mac-mono/Hollowtide.app --args -mute -screen-fullscreen 1 -screen-width 3456 -screen-height 2168 -logFile $(UPROJ)/Logs/perfresume.log -map maps/valley -parade perfresume -savefile $(SAVE)
# Every render switch in one launch, about 3 minutes: make perf-switches SAVE=<save .txt copy> (one tagged line per switch in the perf file).
perf-switches:
	bash tools/one-game.sh
	open -n $(UPROJ)/build/mac-mono/Hollowtide.app --args -mute -screen-fullscreen 1 -screen-width 3456 -screen-height 2168 -logFile $(UPROJ)/Logs/perfswitches.log -map maps/valley -parade perfswitches -savefile $(SAVE)
# The short perfresume, under 2 minutes: day, night crowd, morning, one tagged line each.
perf-quick:
	bash tools/one-game.sh
	open -n $(UPROJ)/build/mac-mono/Hollowtide.app --args -mute -screen-fullscreen 1 -screen-width 3456 -screen-height 2168 -logFile $(UPROJ)/Logs/perfquick.log -map maps/valley -parade perfquick -savefile $(SAVE)
perf-replay:
	bash tools/one-game.sh
	open -n $(UPROJ)/build/mac-mono/Hollowtide.app --args -mute -screen-fullscreen 1 -screen-width 3456 -screen-height 2168 -logFile $(UPROJ)/Logs/perfreplay.log -map maps/valley -parade perfreplay -waitkey
perf-stress:
	bash tools/one-game.sh
	open -n $(UPROJ)/build/mac-mono/Hollowtide.app --args -mute -screen-fullscreen 1 -screen-width 3456 -screen-height 2168 -logFile $(UPROJ)/Logs/perfstress.log -map maps/valley -parade perfstress -enemycap 4500 -waitkey

.PHONY: play-full
play-full:
	bash tools/one-game.sh
	open -n $(UPROJ)/build/mac/Hollowtide.app
# The players' games and the shared leaderboard (1 Dec): one Cloudflare Worker and its D1 database, game/server/.
server-deploy:
	npx --yes wrangler deploy --config game/server/wrangler.toml
server-check:
	bash game/server/check.sh
# Download every recorded game, one replayable file each, under tmp/players/<build>/
games:
	python3 -I game/server/pull_games.py
