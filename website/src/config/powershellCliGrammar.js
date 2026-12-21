// @ts-check

/**
 * Lightweight Shiki TextMate grammar for PowerShell CLI snippets.
 *
 * Shiki's built-in PowerShell grammar targets Verb-Noun cmdlets and single-dash parameters, leaving
 * external CLI invocations (`ytup upload --video ...`) mostly uncolored and splitting `--flag`
 * dashes as red operators. This grammar highlights CLI commands, `--flag`/`-f` options, arguments,
 * strings, comments, `$env:` variables, and backtick (`` ` ``) line continuations in the same
 * visual palette as `bash` under `github-dark-default`.
 */
export const powershellCliGrammar = {
  name: 'powershell',
  aliases: ['pwsh', 'ps1'],
  scopeName: 'source.powershell',
  patterns: [
    { include: '#comment' },
    { include: '#line-continuation' },
    { include: '#string-double' },
    { include: '#string-single' },
    { include: '#variable' },
    { include: '#command-head' },
    { include: '#option' },
    { include: '#argument' },
  ],
  repository: {
    comment: {
      name: 'comment.line.number-sign.powershell',
      match: '#.*$',
    },
    'line-continuation': {
      name: 'keyword.operator.line-continuation.powershell',
      match: '`\\s*$',
    },
    'string-double': {
      name: 'string.quoted.double.powershell',
      begin: '"',
      end: '"',
      patterns: [
        {
          name: 'constant.character.escape.powershell',
          match: '`.',
        },
      ],
    },
    'string-single': {
      name: 'string.quoted.single.powershell',
      begin: "'",
      end: "'",
      patterns: [
        {
          name: 'constant.character.escape.powershell',
          match: "''",
        },
      ],
    },
    variable: {
      name: 'variable.other.readwrite.powershell',
      match: '\\$(?:env:)?[A-Za-z_][A-Za-z0-9_]*',
    },
    'command-head': {
      // Match the executable at column 0 (non-indented command line), e.g. `ytup`, `dotnet`, `./src/.../ytup.exe`
      match: '^((?:\\./|\\.[\\\\/])?[A-Za-z0-9._\\\\/-]+)(?=\\s|$)',
      captures: {
        1: { name: 'entity.name.command.powershell' },
      },
    },
    option: {
      // Match GNU `--long-option`, `-short`, or ffmpeg-style `-c:v` / `-b:a` flags
      name: 'constant.other.option.powershell',
      match: '(?<=^|\\s)--?[A-Za-z0-9][A-Za-z0-9:_-]*(?=\\s|$|=)',
    },
    argument: {
      // Match bare subcommands, file paths, URLs, and positional arguments (excluding trailing backtick)
      name: 'string.unquoted.argument.powershell',
      match: '(?<=\\s)[^\\s"\'`#]+',
    },
  },
};
