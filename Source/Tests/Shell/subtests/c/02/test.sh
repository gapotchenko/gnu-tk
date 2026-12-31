#!/bin/sh

# =============================================================================
# Test C02
# Tests file system path mapping functionality.
# =============================================================================

set -eu

echo "Test C02"

# A leading dash belongs to the file name, even when it matches a converter option.
for direction in -h -g; do
    expected=$(gnu-tk.sh path "$direction" -a ./--help)
    actual=$(gnu-tk.sh path "$direction" -a -- --help)
    if [ "$actual" != "$expected" ]; then
        echo "Unexpected $direction: $actual"
        exit 2
    fi
done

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
        # Pass the literal tilde so GNU-TK performs the expansion.
        # shellcheck disable=SC2088
        [ "$(gnu-tk.sh path -h -a '~/.config')" = 'C:\Test Home\.config' ]
        [ "$(gnu-tk.sh path -h '~other/file')" = '~other\file' ]
        [ "$(gnu-tk.sh path -h 'dir/~/file')" = 'dir\~\file' ]
    fi
elif [ "$GNU_TK_HOST_OS" = linux ]; then
    if [ -n "${WSL_DISTRO_NAME:-}" ]; then
        # Native GNU-TK inside WSL maps paths to the Windows host and back.
        host_path=$(wslpath -w /tmp)
        [ "$(gnu-tk.sh path -h /tmp)" = "$host_path" ]
        [ "$(gnu-tk.sh path -g "$host_path")" = /tmp ]
        [ "$(gnu-tk.sh path -g -a /tmp)" = /tmp ]
    fi
fi

# Guest -> guest format translation
expected=/phony
actual=$(gnu-tk.sh path -g /phony)
if [ "$actual" != "$expected" ]; then
    echo "Unexpected: $actual"
    exit 2
fi
