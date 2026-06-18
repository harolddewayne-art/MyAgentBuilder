#Requires -Version 7.0
<#
.SYNOPSIS
    Converts UserGuide.md into a print-ready PDF.
.DESCRIPTION
    1. Parses the Markdown and emits semantic HTML.
    2. Wraps it in a professional print stylesheet.
    3. Uses Microsoft Edge headless to render the PDF.
    4. Falls back to opening the HTML in your default browser so you can
       File -> Print -> "Save as PDF" / "Microsoft Print to PDF" manually.
.OUTPUTS
    C:\Users\harol\VSE Projects\MyAgentBuilder\UserGuide.pdf
#>

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$ProjectDir = Split-Path $MyInvocation.MyCommand.Path -Parent
$InputMd    = Join-Path $ProjectDir 'UserGuide.md'
$OutputPdf  = Join-Path $ProjectDir 'UserGuide.pdf'
$TempHtml   = Join-Path $env:TEMP   'MAB_UserGuide_Print.html'
$TempPdf    = Join-Path $env:TEMP   'MAB_UserGuide_Output.pdf'

# ─────────────────────────────────────────────────────────────────────────────
#  Utility helpers
# ─────────────────────────────────────────────────────────────────────────────

function Escape-Html([string]$s) {
    $s -replace '&','&amp;' -replace '<','&lt;' -replace '>','&gt;'
}

# Apply inline Markdown spans to a single text fragment.
function Apply-Inline([string]$text) {
    $t = Escape-Html $text

    # Inline code  (wins over bold/italic)
    $t = [regex]::Replace($t, '`([^`]+)`', '<code>$1</code>')

    # Bold + italic
    $t = [regex]::Replace($t, '\*\*\*(.+?)\*\*\*', '<strong><em>$1</em></strong>')

    # Bold
    $t = [regex]::Replace($t, '\*\*(.+?)\*\*', '<strong>$1</strong>')

    # Italic  (not preceded/followed by another *)
    $t = [regex]::Replace($t, '(?<!\*)\*(?!\*)(.+?)(?<!\*)\*(?!\*)', '<em>$1</em>')

    # Anchor-only links  [text](#ref) → plain text  (PDF has no in-page anchors)
    $t = [regex]::Replace($t, '\[([^\]]+)\]\(#[^)]*\)', '$1')

    # External links
    $t = [regex]::Replace($t, '\[([^\]]+)\]\(([^)]+)\)', '<a href="$2">$1</a>')

    return $t
}

# ─────────────────────────────────────────────────────────────────────────────
#  Core Markdown → HTML body converter
# ─────────────────────────────────────────────────────────────────────────────

function Convert-MdToBody([string]$md) {
    $sb    = [System.Text.StringBuilder]::new(131072)
    $lines = $md -split "`r?`n"

    $inPre  = $false
    $inUl   = $false
    $inOl   = $false
    $inTbl  = $false
    $tHead  = $false   # true once the header/body separator has been emitted

    foreach ($raw in $lines) {
        $line = $raw.TrimEnd()

        # ── Fenced code block ─────────────────────────────────────────
        if ($line -match '^```(.*)') {
            if ($inUl)  { [void]$sb.AppendLine('</ul>');  $inUl  = $false }
            if ($inOl)  { [void]$sb.AppendLine('</ol>');  $inOl  = $false }
            if ($inTbl) { [void]$sb.AppendLine('</tbody></table>'); $inTbl = $false; $tHead = $false }

            if ($inPre) {
                [void]$sb.AppendLine('</code></pre>')
                $inPre = $false
            } else {
                $lang = $Matches[1].Trim()
                $cls  = if ($lang) { " class=`"lang-$lang`"" } else { '' }
                [void]$sb.AppendLine("<pre><code$cls>")
                $inPre = $true
            }
            continue
        }

        # ── Inside a code fence: emit verbatim (HTML-escaped) ─────────
        if ($inPre) {
            [void]$sb.AppendLine((Escape-Html $line))
            continue
        }

        # ── Table row ─────────────────────────────────────────────────
        if ($line -match '^\|') {
            # Separator row  |---|---|
            if ($line -match '^\|\s*[-:| ]+\s*\|$') {
                if ($inTbl -and -not $tHead) {
                    [void]$sb.AppendLine('</thead><tbody>')
                    $tHead = $true
                }
                continue
            }
            $cells = ($line -split '\|') | Where-Object { $_ -ne '' } | ForEach-Object { $_.Trim() }
            if (-not $inTbl) {
                if ($inUl) { [void]$sb.AppendLine('</ul>'); $inUl = $false }
                if ($inOl) { [void]$sb.AppendLine('</ol>'); $inOl = $false }
                [void]$sb.Append('<table><thead><tr>')
                foreach ($c in $cells) { [void]$sb.Append("<th>$(Apply-Inline $c)</th>") }
                [void]$sb.AppendLine('</tr>')
                $inTbl = $true; $tHead = $false
            } else {
                [void]$sb.Append('<tr>')
                foreach ($c in $cells) { [void]$sb.Append("<td>$(Apply-Inline $c)</td>") }
                [void]$sb.AppendLine('</tr>')
            }
            continue
        }

        # ── Leaving a table ───────────────────────────────────────────
        if ($inTbl) {
            [void]$sb.AppendLine('</tbody></table>')
            $inTbl = $false; $tHead = $false
        }

        # ── Blank line ────────────────────────────────────────────────
        if ($line -eq '') {
            if ($inUl) { [void]$sb.AppendLine('</ul>'); $inUl = $false }
            if ($inOl) { [void]$sb.AppendLine('</ol>'); $inOl = $false }
            continue
        }

        # ── ATX headings  # … ###### ──────────────────────────────────
        if ($line -match '^(#{1,6})\s+(.+)$') {
            if ($inUl) { [void]$sb.AppendLine('</ul>'); $inUl = $false }
            if ($inOl) { [void]$sb.AppendLine('</ol>'); $inOl = $false }
            $lvl  = $Matches[1].Length
            $text = Apply-Inline $Matches[2]
            [void]$sb.AppendLine("<h$lvl>$text</h$lvl>")
            continue
        }

        # ── Horizontal rule ───────────────────────────────────────────
        if ($line -match '^-{3,}\s*$') {
            if ($inUl) { [void]$sb.AppendLine('</ul>'); $inUl = $false }
            if ($inOl) { [void]$sb.AppendLine('</ol>'); $inOl = $false }
            [void]$sb.AppendLine('<hr>')
            continue
        }

        # ── Blockquote ────────────────────────────────────────────────
        if ($line -match '^>\s*(.*)$') {
            if ($inUl) { [void]$sb.AppendLine('</ul>'); $inUl = $false }
            if ($inOl) { [void]$sb.AppendLine('</ol>'); $inOl = $false }
            [void]$sb.AppendLine("<blockquote><p>$(Apply-Inline $Matches[1])</p></blockquote>")
            continue
        }

        # ── Unordered list item ───────────────────────────────────────
        if ($line -match '^-\s+(.+)$') {
            if ($inOl) { [void]$sb.AppendLine('</ol>'); $inOl = $false }
            if (-not $inUl) { [void]$sb.AppendLine('<ul>'); $inUl = $true }
            [void]$sb.AppendLine("<li>$(Apply-Inline $Matches[1])</li>")
            continue
        }

        # ── Ordered list item ─────────────────────────────────────────
        if ($line -match '^\d+\.\s+(.+)$') {
            if ($inUl) { [void]$sb.AppendLine('</ul>'); $inUl = $false }
            if (-not $inOl) { [void]$sb.AppendLine('<ol>'); $inOl = $true }
            [void]$sb.AppendLine("<li>$(Apply-Inline $Matches[1])</li>")
            continue
        }

        # ── Plain paragraph line ──────────────────────────────────────
        if ($inUl) { [void]$sb.AppendLine('</ul>'); $inUl = $false }
        if ($inOl) { [void]$sb.AppendLine('</ol>'); $inOl = $false }
        [void]$sb.AppendLine("<p>$(Apply-Inline $line)</p>")
    }

    # Close anything still open
    if ($inUl)  { [void]$sb.AppendLine('</ul>') }
    if ($inOl)  { [void]$sb.AppendLine('</ol>') }
    if ($inTbl) { [void]$sb.AppendLine('</tbody></table>') }
    if ($inPre) { [void]$sb.AppendLine('</code></pre>') }

    return $sb.ToString()
}

# ─────────────────────────────────────────────────────────────────────────────
#  Full HTML document with print-optimised CSS
# ─────────────────────────────────────────────────────────────────────────────

function Build-HtmlDocument([string]$body) {
    $date = Get-Date -Format 'MMMM d, yyyy'
    return @"
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="UTF-8">
<title>MyAgentBuilder — User Guide</title>
<style>

/* ═══════════════════════════════════════════════════
   PAGE SETUP
═══════════════════════════════════════════════════ */
@page {
  size: letter portrait;
  margin: 0.85in 0.80in 0.90in 0.80in;
  @bottom-right {
    content: "Page " counter(page) " of " counter(pages);
    font-family: 'Segoe UI', Arial, sans-serif;
    font-size: 8pt;
    color: #718096;
  }
  @bottom-left {
    content: "MyAgentBuilder — User Guide";
    font-family: 'Segoe UI', Arial, sans-serif;
    font-size: 8pt;
    color: #718096;
  }
}
@page :first {
  @bottom-left  { content: ''; }
  @bottom-right { content: ''; }
}

/* ═══════════════════════════════════════════════════
   RESET
═══════════════════════════════════════════════════ */
*, *::before, *::after { box-sizing: border-box; margin: 0; padding: 0; }

/* ═══════════════════════════════════════════════════
   BODY & BASE TYPOGRAPHY
═══════════════════════════════════════════════════ */
body {
  font-family: Georgia, 'Times New Roman', serif;
  font-size: 10.5pt;
  line-height: 1.65;
  color: #1a202c;
  background: #ffffff;
}

/* ═══════════════════════════════════════════════════
   COVER — first H1 treated as a cover heading
═══════════════════════════════════════════════════ */
h1:first-of-type {
  font-family: 'Segoe UI', Calibri, Arial, sans-serif;
  font-size: 28pt;
  font-weight: 800;
  color: #1a365d;
  border-bottom: 4px solid #1a365d;
  padding-bottom: 10pt;
  margin: 28pt 0 6pt 0;
  letter-spacing: -0.5pt;
  page-break-after: avoid;
}

/* ═══════════════════════════════════════════════════
   HEADINGS
═══════════════════════════════════════════════════ */
h1 {
  font-family: 'Segoe UI', Calibri, Arial, sans-serif;
  font-size: 20pt;
  font-weight: 700;
  color: #1a365d;
  border-bottom: 2.5px solid #1a365d;
  padding-bottom: 6pt;
  margin: 26pt 0 12pt 0;
  page-break-after: avoid;
}
h2 {
  font-family: 'Segoe UI', Calibri, Arial, sans-serif;
  font-size: 14.5pt;
  font-weight: 700;
  color: #2c5282;
  background: #f0f7ff;
  border-left: 5px solid #3182ce;
  padding: 5pt 10pt;
  margin: 24pt 0 10pt 0;
  page-break-after: avoid;
  break-before: auto;
}
h3 {
  font-family: 'Segoe UI', Calibri, Arial, sans-serif;
  font-size: 12pt;
  font-weight: 600;
  color: #2b6cb0;
  border-bottom: 1px dotted #bee3f8;
  padding-bottom: 2pt;
  margin: 16pt 0 7pt 0;
  page-break-after: avoid;
}
h4 {
  font-family: 'Segoe UI', Calibri, Arial, sans-serif;
  font-size: 10.5pt;
  font-weight: 600;
  color: #2c5282;
  margin: 12pt 0 5pt 0;
  page-break-after: avoid;
}
h5, h6 {
  font-family: 'Segoe UI', Calibri, Arial, sans-serif;
  font-size: 10pt;
  font-weight: 600;
  color: #4a5568;
  margin: 10pt 0 4pt 0;
  page-break-after: avoid;
}

/* ═══════════════════════════════════════════════════
   PARAGRAPHS
═══════════════════════════════════════════════════ */
p {
  margin: 0 0 8pt 0;
  orphans: 3;
  widows: 3;
}

/* ═══════════════════════════════════════════════════
   LINKS
═══════════════════════════════════════════════════ */
a { color: #2b6cb0; text-decoration: none; }

/* ═══════════════════════════════════════════════════
   HORIZONTAL RULE
═══════════════════════════════════════════════════ */
hr {
  border: none;
  border-top: 1.5px solid #bee3f8;
  margin: 18pt 0;
}

/* ═══════════════════════════════════════════════════
   BLOCKQUOTE  (used for tips / notes)
═══════════════════════════════════════════════════ */
blockquote {
  border-left: 4px solid #3182ce;
  background: #ebf8ff;
  margin: 10pt 0;
  padding: 8pt 14pt;
  border-radius: 0 4pt 4pt 0;
  page-break-inside: avoid;
}
blockquote p {
  margin: 0;
  font-style: italic;
  color: #2c5282;
}

/* ═══════════════════════════════════════════════════
   LISTS
═══════════════════════════════════════════════════ */
ul, ol {
  margin: 4pt 0 9pt 22pt;
  padding: 0;
}
li { margin: 3pt 0; line-height: 1.55; }
li strong { color: #2c5282; }

/* ═══════════════════════════════════════════════════
   TABLES
═══════════════════════════════════════════════════ */
table {
  border-collapse: collapse;
  width: 100%;
  margin: 12pt 0 16pt 0;
  font-family: 'Segoe UI', Calibri, Arial, sans-serif;
  font-size: 9.5pt;
  page-break-inside: avoid;
}
thead { background: #1a365d; }
th {
  color: #ffffff;
  padding: 6pt 10pt;
  text-align: left;
  font-weight: 600;
  letter-spacing: 0.2pt;
  border: 1px solid #1a365d;
}
td {
  padding: 5pt 10pt;
  border: 1px solid #bee3f8;
  vertical-align: top;
}
tr:nth-child(even) td { background: #f0f7ff; }

/* ═══════════════════════════════════════════════════
   INLINE CODE
═══════════════════════════════════════════════════ */
code {
  font-family: Consolas, 'Courier New', monospace;
  font-size: 9pt;
  background: #edf2f7;
  color: #c53030;
  padding: 1pt 4pt;
  border-radius: 2pt;
  white-space: nowrap;
}

/* ═══════════════════════════════════════════════════
   CODE BLOCKS
═══════════════════════════════════════════════════ */
pre {
  background: #1e2533;
  border-left: 4px solid #3182ce;
  padding: 11pt 13pt;
  margin: 10pt 0 14pt 0;
  border-radius: 0 4pt 4pt 0;
  white-space: pre-wrap;
  word-break: break-all;
  page-break-inside: avoid;
}
pre code {
  font-family: Consolas, 'Courier New', monospace;
  font-size: 8.5pt;
  line-height: 1.55;
  color: #e2e8f0;
  background: none;
  padding: 0;
  border-radius: 0;
  white-space: pre-wrap;
}

/* ═══════════════════════════════════════════════════
   PRINT HELPERS
═══════════════════════════════════════════════════ */
@media print {
  h2 { break-before: auto; }
  pre, table, blockquote, figure { break-inside: avoid; }
}

/* ═══════════════════════════════════════════════════
   COVER META LINE  (version / date below title)
═══════════════════════════════════════════════════ */
.cover-meta {
  font-family: 'Segoe UI', Calibri, Arial, sans-serif;
  font-size: 10pt;
  color: #4a5568;
  margin-bottom: 24pt;
}
</style>
</head>
<body>
<!-- cover meta injected just after the first h1 via JS below -->
$body
<script>
// Insert a cover-meta line directly after the first h1
(function(){
  var h1 = document.querySelector('h1');
  if (!h1) return;
  var div = document.createElement('p');
  div.className = 'cover-meta';
  div.textContent = 'Version 1.0  •  Generated $date';
  h1.insertAdjacentElement('afterend', div);
})();
</script>
</body>
</html>
"@
}

# ─────────────────────────────────────────────────────────────────────────────
#  Find Edge
# ─────────────────────────────────────────────────────────────────────────────

function Find-Edge {
    $candidates = @(
        "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe",
        "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
        "$env:LOCALAPPDATA\Microsoft\Edge\Application\msedge.exe"
    )
    return $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}

# ─────────────────────────────────────────────────────────────────────────────
#  PDF via Edge headless
# ─────────────────────────────────────────────────────────────────────────────

function Invoke-EdgePdf([string]$edgePath, [string]$htmlFile, [string]$pdfDest) {
    # Remove any leftover temp PDF
    if (Test-Path $TempPdf) { Remove-Item $TempPdf -Force }

    $fileUrl = 'file:///' + ($htmlFile -replace '\\', '/' -replace ' ', '%20')

    # --print-to-pdf writes to $TempPdf (a path guaranteed to have no spaces)
    $edgeArgs = @(
        '--headless=new',
        '--disable-gpu',
        '--no-sandbox',
        '--run-all-compositor-stages-before-draw',
        '--disable-extensions',
        "--print-to-pdf=$TempPdf",
        $fileUrl
    )

    Write-Host "  Running Edge headless..." -ForegroundColor DarkCyan
    $proc = Start-Process -FilePath $edgePath -ArgumentList $edgeArgs `
                          -Wait -PassThru -NoNewWindow
    Start-Sleep -Milliseconds 800   # allow file flush

    # Edge < 109 used --headless (not --headless=new); retry with old flag
    if (-not (Test-Path $TempPdf) -or (Get-Item $TempPdf -ErrorAction SilentlyContinue).Length -lt 1024) {
        if (Test-Path $TempPdf) { Remove-Item $TempPdf -Force }
        $edgeArgs[0] = '--headless'
        Write-Host "  Retrying with legacy --headless flag..." -ForegroundColor DarkYellow
        Start-Process -FilePath $edgePath -ArgumentList $edgeArgs -Wait -NoNewWindow
        Start-Sleep -Milliseconds 800
    }

    if ((Test-Path $TempPdf) -and (Get-Item $TempPdf).Length -gt 1024) {
        Copy-Item $TempPdf $pdfDest -Force
        Remove-Item $TempPdf -Force
        return $true
    }
    return $false
}

# ─────────────────────────────────────────────────────────────────────────────
#  MAIN
# ─────────────────────────────────────────────────────────────────────────────

Write-Host ''
Write-Host '═══════════════════════════════════════════════' -ForegroundColor Cyan
Write-Host '  MyAgentBuilder — UserGuide PDF Builder'         -ForegroundColor Cyan
Write-Host '═══════════════════════════════════════════════' -ForegroundColor Cyan
Write-Host ''

if (-not (Test-Path $InputMd)) {
    Write-Error "UserGuide.md not found at: $InputMd"
    exit 1
}

# Step 1 — Parse
Write-Host '[1/4] Reading Markdown...' -ForegroundColor White
$markdown = [System.IO.File]::ReadAllText($InputMd, [System.Text.Encoding]::UTF8)
Write-Host "      $($markdown.Split("`n").Count) lines loaded." -ForegroundColor Gray

# Step 2 — Convert
Write-Host '[2/4] Converting Markdown -> HTML...' -ForegroundColor White
$body     = Convert-MdToBody $markdown
$fullHtml = Build-HtmlDocument $body
[System.IO.File]::WriteAllText($TempHtml, $fullHtml, [System.Text.Encoding]::UTF8)
Write-Host "      HTML written: $TempHtml" -ForegroundColor Gray

# Step 3 — Render PDF
Write-Host '[3/4] Rendering PDF...' -ForegroundColor White
$edge   = Find-Edge
$success = $false

if ($edge) {
    Write-Host "      Edge: $edge" -ForegroundColor Gray
    $success = Invoke-EdgePdf -edgePath $edge -htmlFile $TempHtml -pdfDest $OutputPdf
}

# Step 4 — Report
Write-Host '[4/4] Done.' -ForegroundColor White
Write-Host ''

if ($success) {
    $kb = [math]::Round((Get-Item $OutputPdf).Length / 1KB, 1)
    Write-Host '  PDF created successfully!' -ForegroundColor Green
    Write-Host ''
    Write-Host "  Location : $OutputPdf" -ForegroundColor Cyan
    Write-Host "  Size     : $kb KB"     -ForegroundColor Cyan
    Write-Host ''
    Write-Host '  Opening PDF...' -ForegroundColor DarkGray
    Start-Process $OutputPdf
} else {
    Write-Host '  Edge headless PDF rendering was not available on this system.' -ForegroundColor Yellow
    Write-Host ''
    Write-Host '  A fully-styled HTML version has been opened in your browser.' -ForegroundColor Yellow
    Write-Host '  To save as PDF:'                                               -ForegroundColor Yellow
    Write-Host '    1. Press Ctrl+P  (or File -> Print)'                        -ForegroundColor White
    Write-Host '    2. Set Destination to "Save as PDF" or'                     -ForegroundColor White
    Write-Host '       "Microsoft Print to PDF"'                                -ForegroundColor White
    Write-Host '    3. Set Paper size to Letter, Margins to Default'            -ForegroundColor White
    Write-Host '    4. Enable "Background graphics" for colored headers'        -ForegroundColor White
    Write-Host "    5. Save to: $OutputPdf"                                     -ForegroundColor White
    Write-Host ''
    Start-Process $TempHtml
}
Write-Host '═══════════════════════════════════════════════' -ForegroundColor Cyan
