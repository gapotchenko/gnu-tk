#!/bin/sh

# =============================================================================
# Test C02
# Tests file system path mapping functionality.
# =============================================================================

set -eu

echo "Test C02"

if [ "$GNU_TK_HOST_OS" = "windows" ]; then
    # Host -> host format translation
    expected='C:\Phony'
    actual=$(gnu-tk.sh path -h 'C:/Phony')
    if [ "$actual" != "$expected" ]; then
        echo "Unexpected: $actual"
        exit 2
    fi

    if [ "$GNU_TK_TOOLKIT" = busybox ]; then
        export HOME='C:/Test Home'
        [ "$(gnu-tk.sh path -h '~')" = 'C:\Test Home' ]
        [ "$(gnu-tk.sh path -h -a '~/.config')" = 'C:\Test Home\.config' ]
        [ "$(gnu-tk.sh path -h '~other/file')" = '~other\file' ]
        [ "$(gnu-tk.sh path -h 'dir/~/file')" = 'dir\~\file' ]
    fi
fi

# Guest -> guest format translation
expected=/phony
actual=$(gnu-tk.sh path -g /phony)
if [ "$actual" != "$expected" ]; then
    echo "Unexpected: $actual"
    exit 2
fi
