@echo off
setlocal

set "HTML=C:\Users\harol\VSE Projects\MyAgentBuilder\UserGuide.html"
set "PDF=C:\Users\harol\VSE Projects\MyAgentBuilder\UserGuide.pdf"
set "URL=file:///C:/Users/harol/VSE%%20Projects/MyAgentBuilder/UserGuide.html"

echo Looking for Microsoft Edge...

set "EDGE="
if exist "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" (
    set "EDGE=C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
) else if exist "C:\Program Files\Microsoft\Edge\Application\msedge.exe" (
    set "EDGE=C:\Program Files\Microsoft\Edge\Application\msedge.exe"
)

if "%EDGE%"=="" (
    echo ERROR: Microsoft Edge not found.
    echo Please open UserGuide.html in Edge and press Ctrl+P to print to PDF.
    pause
    exit /b 1
)

echo Found Edge: %EDGE%
echo Converting HTML to PDF...

"%EDGE%" --headless=new --print-to-pdf="%PDF%" --no-pdf-header-footer --print-to-pdf-no-header "%URL%"

if exist "%PDF%" (
    echo.
    echo SUCCESS: UserGuide.pdf created.
    echo Location: %PDF%
    echo.
    start "" "%PDF%"
) else (
    echo.
    echo PDF not created. Trying alternate headless flag...
    "%EDGE%" --headless --print-to-pdf="%PDF%" --no-pdf-header-footer "%URL%"
    if exist "%PDF%" (
        echo SUCCESS: UserGuide.pdf created.
        start "" "%PDF%"
    ) else (
        echo FAILED: Could not generate PDF automatically.
        echo Please open UserGuide.html in Edge and press Ctrl+P to save as PDF.
    )
)

pause
