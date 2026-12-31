#!/bin/sh

# =============================================================================
# Test A02
# Tests arguments passing for command line.
# =============================================================================

set -eu

echo "Test A02"

expected="a b c"
actual=$(gnu-tk.sh -l echo a b c)

if [ "$actual" != "$expected" ]; then
    echo "Unexpected: $actual"
    exit 2
fi

# Options, command names and response file tokens belong to the child.
expected='--help path list check -q @missing -- --version'
actual=$(gnu-tk.sh -l echo --help path list check -q @missing -- --version)
if [ "$actual" != "$expected" ]; then
    echo "Unexpected: $actual"
    exit 2
fi
