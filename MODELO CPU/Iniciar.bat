@echo off
chcp 65001 >nul
title Asistente de IA Local (CPU + Qwen2.5 14B) - Inicializador
echo ========================================================
echo   CONFIGURANDO ENTORNO CPU (RAM 64GB) + QWEN 2.5 14B
echo ========================================================
echo.

cd /d "%~dp0"

:: 1. Descargar motor llama.cpp (CPU x64) si no existe
if not exist "llama-server.exe" (
    echo [1/3] Descargando motor de IA (CPU x64)...
    curl.exe -# -L -o motor.zip "https://github.com/ggml-org/llama.cpp/releases/download/b11582/llama-b11582-bin-win-cpu-x64.zip"
    if errorlevel 1 (
        echo ERROR: No se pudo descargar llama.cpp.
        pause
        exit /b 1
    )
    echo Extrayendo motor...
    tar.exe -xf motor.zip
    del motor.zip >nul 2>&1
    for /d %%i in (llama-*) do move /y "%%i\*" . >nul 2>&1 & rmdir "%%i" >nul 2>&1
    echo.
) else (
    echo [1/3] Motor de IA encontrado correctamente.
)

:: 2. Descargar modelo Qwen2.5-14B-Instruct (Q4_K_M ~8.99 GB) si no existe
if not exist "modelo.gguf" (
    echo [2/3] Descargando Qwen2.5-14B-Instruct Q4_K_M (Aprox 9 GB)...
    echo Ideal para i9-13900K + 64GB RAM. Si se corta, vuelve a ejecutar para reanudar.
    curl.exe -# -L -C - -o modelo.gguf "https://huggingface.co/bartowski/Qwen2.5-14B-Instruct-GGUF/resolve/main/Qwen2.5-14B-Instruct-Q4_K_M.gguf?download=true"
    if errorlevel 1 (
        echo ERROR: La descarga del modelo fallo o se interrumpio. Vuelve a ejecutar Iniciar.bat para reanudar.
        pause
        exit /b 1
    )
    echo.
) else (
    echo [2/3] Archivo de modelo (modelo.gguf) encontrado.
)

:: 3. Compilar ejecutable AgenteIterador.exe localmente si no existe
if not exist "AgenteIterador.exe" (
    echo [3/3] Compilando AgenteIterador.exe localmente...
    dotnet publish AgenteIterador.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o bin\publish
    if errorlevel 1 (
        echo ERROR: Fallo la compilacion de AgenteIterador.exe. Verifica que .NET SDK este instalado.
        pause
        exit /b 1
    )
    if exist "bin\publish\AgenteIterador.exe" (
        copy /y "bin\publish\AgenteIterador.exe" "AgenteIterador.exe" >nul
    )
) else (
    echo [3/3] Ejecutable AgenteIterador.exe encontrado.
)

:: 4. Seleccionar tema/curso si hay archivos en la carpeta "temas"
if exist "temas\*.txt" goto :menu_temas
if exist "temas\*.md" goto :menu_temas
goto :iniciar_agente

:menu_temas
setlocal enabledelayedexpansion
echo.
echo ========================================================
echo   SELECCIONAR CONTEXTO DE CURSO (carpeta "temas")
echo ========================================================
set count=0
for %%f in ("temas\*.txt" "temas\*.md") do (
    set /a count+=1
    set "tema_!count!=%%~f"
    echo   [!count!] %%~nxf
)
echo   [0] Mantener el tema.txt actual
echo.
set "opcion=0"
set /p "opcion=Elige el numero del curso (Enter = 0): "
if not "!opcion!"=="0" (
    if defined tema_!opcion! (
        for %%x in (!opcion!) do copy /y "!tema_%%x!" "tema.txt" >nul
        echo [OK] Tema activado en tema.txt.
    ) else (
        echo [AVISO] Opcion no valida, se mantiene el tema.txt actual.
    )
)
endlocal

:iniciar_agente
:: 5. Iniciar la aplicacion
echo.
echo Iniciando Agente en CPU...
if exist "AgenteIterador.exe" (
    powershell -Command "Unblock-File -Path 'AgenteIterador.exe'" >nul 2>&1
    start "" AgenteIterador.exe
    echo.
    echo ========================================================
    echo  ¡Agente CPU + Qwen2.5 14B iniciado con exito!
    echo ========================================================
    echo.
    echo ATAJOS DE TECLADO:
    echo  * CTRL + ALT + Z : Selecciona texto y presiona estas teclas.
    echo                     La IA lo procesara y lo reemplazara
    echo                     en tu portapapeles (Ctrl + V para pegar).
    echo.
    echo  * CTRL + ALT + Q : Cierra el Agente y apaga el servidor local.
    echo.
    echo ========================================================
    echo Veras la notificacion "El dia esta soleado" cuando la IA este lista.
    echo ========================================================
) else (
    echo ERROR: No se pudo encontrar ni compilar AgenteIterador.exe.
    pause
    exit /b 1
)

timeout /t 6 >nul
