#!/usr/bin/env bash
# Bouwt uitgave/Bureaustijl.exe. Haalt de compiler en de Windows-headers een keer op in tools/.
set -euo pipefail
cd "$(dirname "$0")"
LLVM=20260407; SDK=10.0.26100.9457
if [ ! -d tools/llvm ]; then
  mkdir -p tools/llvm.tmp
  curl -fL "https://github.com/mstorsjo/llvm-mingw/releases/download/$LLVM/llvm-mingw-$LLVM-ucrt-ubuntu-22.04-x86_64.tar.xz" | tar xJ -C tools/llvm.tmp --strip-components=1
  mv tools/llvm.tmp tools/llvm
fi
if [ ! -d tools/include ]; then
  curl -fL -o tools/sdk.zip "https://api.nuget.org/v3-flatcontainer/microsoft.windows.sdk.cpp/$SDK/microsoft.windows.sdk.cpp.$SDK.nupkg"
  python3 - <<'PY'
# De headers staan met kleine letters in het pakket, maar verwijzen met hoofdletters naar elkaar.
import os, re, zipfile
z = zipfile.ZipFile("tools/sdk.zip"); key = "/cppwinrt/winrt/"
files = {n.split(key, 1)[1]: z.read(n).decode("utf-8", "ignore") for n in z.namelist() if key in n}
names = {}
for text in files.values():
    for m in re.findall(r'#include "winrt/([^"]+)"', text): names[m.lower()] = m
for n in ("", ".Shapes", ".Media", ".Controls"): names[f"windows.ui.xaml{n}.h".lower()] = f"Windows.UI.Xaml{n}.h"
for n in ("Windows.UI.h", "Windows.UI.Core.h", "Windows.Foundation.h", "Windows.Foundation.Collections.h", "Windows.Foundation.Numerics.h"): names[n.lower()] = n
for n, text in files.items():
    path = os.path.join("tools/include.tmp/winrt", names.get(n.lower(), n))
    os.makedirs(os.path.dirname(path), exist_ok=True); open(path, "w").write(text)
os.rename("tools/include.tmp", "tools/include")
PY
fi
mkdir -p app/native uitgave
tools/llvm/bin/x86_64-w64-mingw32-clang++ -std=c++23 -O2 -shared -static -s -DUNICODE -D_UNICODE -DWINVER=0x0A00 -D_WIN32_WINNT=0x0A00 \
  -isystem tools/include tap/tap.cpp tap/tap.def -o app/native/BureaustijlTaakbalk.dll -lole32 -loleaut32 -lruntimeobject -luser32 -ladvapi32
dotnet build app/Bureaustijl.csproj -c Release -o app/bin/uit --nologo -v q
cp app/bin/uit/Bureaustijl.exe uitgave/
