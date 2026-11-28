#!/usr/bin/env bash
# The bots' test stamp is now the "bots" area of the one test stamp (28 Nov, FTT-448): docs/tools/architecture/tests_stamp.sh.
# Kept under this name so make bots-test and runs already started keep working.
exec bash "$(dirname "$0")/tests_stamp.sh" bots "$@"
