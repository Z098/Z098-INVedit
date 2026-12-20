# Human test record for v1.1.0

Tested by the user on a separate computer, using the test kit built from
tests/make-test-kit.ps1 and tests/human/TEST-GUIDE.txt (steps 2 to 15; step 1 is setup and
not a test). The results below were reported by the user and recorded by Claude.

Step 13 failed on build 1.1.0-dev6: the Save drop-down menu stayed on top of the file
dialog when "Save to a world file..." was chosen. It was fixed in build 1.1.0-dev7 and
re-tested by the user: Pass.

## Earlier test (not part of the table below)

An earlier 14-step UI scaling guide was also run by the user and passed. Notes from that
run: the item count font and the Enchantment and Book editors needed later fixes; those
fixes are covered by steps 2, 14 and 15 of the current guide.

## Results

| Step | Result | Notes |
|------|--------|-------|
| 2 Item count font at 100 percent | Pass | |
| 3 Item count font at 125 percent | Pass | |
| 4 Item count font at 200 percent | Pass | |
| 5 Item count font at 300 percent | Pass | |
| 6 Stay in front: option is off by default | Pass | |
| 7 Stay in front: turn it on | Pass | |
| 8 Stay in front: Cancel and turn it off | Pass | |
| 9 Stay in front: Reset to defaults and restart | Pass | |
| 10 Worlds folder: empty-list message | Pass | |
| 11 Worlds folder: use your TestSaves folder | Pass | |
| 12 Plain Save writes .inv only | Pass | |
| 13 Save to world, with backup | Pass | Failed on dev6, fixed in dev7, re-tested Pass (1) |
| 14 Enchantment Editor shows names (1.7 item) | Pass | |
| 15 Book editor: Signed checkbox | Pass | |

(1) The drop-down menu stayed on top of the file dialog on 1.1.0-dev6. The backup
behaviour changed after this test (a new timestamped backup per save, see the review
record); the wording of step 13 was updated to match. After the kit was refreshed to
1.1.0-dev10 the user reported step 13 passed again (reported 2026-12-20; the user did not
state the build number in that message and said the re-test was already done).
