# What's New in GNU-TK

## 2027

### GNU-TK 2027.1 (Beta)

Release date: not released yet

- Error messages with diagnostic codes now follow a widely used diagnostic
  format

## 2026

### GNU-TK 2026.2

Release date: December 31, 2026

- Built-in BusyBox for Windows upgraded to
  `v1.39.0-FRP-6354-g5f09fb446 (2025-10-27)`
- Fixed an issue where invalid values in `GNU_TK_ISOLATION` environment variable
  caused an internal error. GNU-TK now reports `GNUTK0009` error with the
  invalid entry and accepted values. It accepts mixed-case names and treats
  lists containing only whitespace and separators as unset
- Fixed an issue where `gnu-tk -t auto` could still use the toolkit specified by
  `GNU_TK_TOOLKIT` environment variable. It now selects a toolkit automatically
  and passes `auto` to nested GNU-TK invocations
- Fixed an issue where automatic path translation for WSL could consume piped
  input before the command started or print spurious `wslpath` errors for
  arguments such as `a:b`
- Fixed an issue where Git, Cygwin, and MSYS2 on Windows could expand wildcards
  such as `*` and `?` during path translation in `gnu-tk path` and `gnu-tk -l`
- Fixed an issue where `gnu-tk -x` on Unix could report an internal error when
  an executable was missing or could not be started. GNU-TK now reports
  `GNUTK0008` with the operating system's error message
- Fixed an issue where `gnu-tk path` could report success and print the original
  path when WSL path translation failed. It now reports `GNUTK0007` error and
  exits with code `1`. On Windows, `gnu-tk path -g -a` now resolves
  drive-relative paths such as `C:README.md` before translating them
- Fixed an issue where BusyBox on Windows could expand literal wildcards such as
  `*` and `?` in command-line arguments before the shell received them
- Fixed an issue where a failing logout script in Cygwin or MSYS2 could cause
  GNU-TK to return `1` regardless of the command's explicit exit code
- Fixed an issue where `gnu-tk -x` and `gnu-tk -f` could resolve file names in
  the guest environment instead of on the host. Both now use host paths
- Fixed an issue where GNU-TK could double backslashes in command-line arguments
  passed to Git, Cygwin, and MSYS2 shells on Windows
- Fixed an issue where `gnu-tk path` could misinterpret file names starting with
  `-` as options or return incorrect paths when using WSL, Cygwin, MSYS2, or Git
- Fixed an issue where the NPM launcher reported success when a signal
  terminated GNU-TK
- Fixed an issue on Windows where `gnu-tk -f -` failed to run scripts piped
  through standard input when using Git, Cygwin, MSYS2, or WSL
- Fixed issues where MSYS2, Cygwin, and Git shells could display non-ASCII
  characters as escape sequences while typing, and Backspace in WSL could delete
  only part of a UTF-8 character
- Fixed an issue where `gnu-tk path` failed to translate paths between Windows
  and Linux when run inside WSL
- Fixed an issue where `gnu-tk path -h` failed to expand a leading `~` to the
  user's home directory when using BusyBox on Windows
- Fixed an issue on Windows and Unix where pressing `Ctrl+C` to interrupt a
  command could cause GNU-TK to exit while the interactive shell was still
  running

### GNU-TK 2026.1

Release date: March 2, 2026

- Added file path translation between host and guest system formats via the
  `gnu-tk path` command
- Added `--verbatim` command-line option that enables direct interpretation of
  the specified command line
- `gnu-tk check` command now now outputs errors to `stderr`
- `GNU_TK_HOST_OS` environment variable is now automatically set in GNU
  environments spawned by GNU-TK. Possible values: `windows`, `macos`, `linux`,
  `freebsd`
- Built-in BusyBox for Windows upgraded to
  `v1.38.0-FRP-5857-g3681e397f (2025-10-10)`

## 2025

### GNU-TK 2025.9

Release date: September 29, 2025

- Introduced MSI setup packages for Windows
- Improved command-line argument handling in Cygwin-based toolchains (Cygwin,
  Git, MSYS2), including automatic correction of quirks related to `\` character
- Fixed an issue with processing `\` character in arguments passed with `-l`
  (`--command-line`) option

### GNU-TK 2025.8

Release date: August 12, 2025

- Added ability to execute an arbitrary file in GNU environment with `-x`
  (`--execute`) option
- Child processes spawned by `gnu-tk` tool have `GNU_TK_VERSION` environment
  variable set, enabling identification of GNU environments managed by GNU-TK
- For MSYS2 toolkits, MSYS2 environment installation path is used as the toolkit
  location
- Fixed issue in NPM package that prevented `gnu-tk` from working with Node
  v18.x

### GNU-TK 2025.7

Release date: August 10, 2025

- Added support for BusyBox
- For MSYS2 toolkit, GNU-TK sets `GNU_TK_MSYS2_REPOSITORY_PREFIX` environment
  variable to simplify working with MSYS2 packages. This value is precomputed
  based on the active MSYS2 environment and can be used to construct the names
  of MSYS2 packages
- BusyBox is now bundled with GNU-TK packages to ensure basic functionality of
  GNU tools on Windows, even when no specialized GNU toolkit is available

### GNU-TK 2025.6

Release date: July 31, 2025

- Portable GNU-TK installations
- Discover MSYS2 setup instances deployed by/for `GHCup` utility
- Fixed translation of file path arguments for `-f` (`--file`) option
- Fixed issue that prevented executable files of an MSYS2 environment to be
  found

### GNU-TK 2025.5

Release date: July 28, 2025

- Added support for GNU toolkit provided by Git for Windows
- WSL toolkit commands are executed using a login shell
- GNU toolkit strictness can be activated by `GNU_TK_STRICT` environment
  variable

### GNU-TK 2025.4

Release date: July 18, 2025

- Use `errexit` and `pipefail` shell options when executing commands and command
  lines (but not files)
- Utilize MSYS2 toolkits installed by `msys2/setup-msys2` GitHub action
- Fixed handling of command arguments for Cygwin and MSYS2 toolkits
- Fixed toolkit deduplication

### GNU-TK 2025.3

Release date: July 17, 2025

- Minimize command line reconstructions which may introduce inaccuracies
- More precise MSYS2 toolkit version detection
- MSYS2 toolkit selection respects the value of `MSYSTEM` environment variable

### GNU-TK 2025.2

Release date: July 16, 2025

- Expansion of naturally occurring shebang arguments
- Automatic translation of file path arguments
- Ability to use only a GNU toolkit that operates within the host environment
  (`-i`/`--integrated` command-line option)

### GNU-TK 2025.1

Release date: July 14, 2025

- Initial release
