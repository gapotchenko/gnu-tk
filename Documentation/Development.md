# GNU-TK Development

## Known Omissions

- Setup for Windows does not provide a choice to do a per-user installation (as
  opposed to the per-machine installation scope)
- GNU-TK installation via HTTPS script is not implemented
- On Windows, the NPM launcher cannot reliably preserve quoting and spacing for
  `--verbatim` command-line option. Node.js exposes parsed arguments through
  `process.argv`, so the launcher cannot reconstruct the original command line
  from them. Invoke `gnu-tk.exe` directly when exact quoting and spacing matter.

## Possible Features

- `gnu-tk open` command with a unified CLI over `start` / `open` / `xdg-open`
  depending on a host system
