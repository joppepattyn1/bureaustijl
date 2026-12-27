#!/usr/bin/env bash
# Maakt een update klaar: ./uitbrengen.sh SLEUTEL.pem NIEUWS.txt MAP
# Het versienummer komt uit app/Bureaustijl.csproj. MAP bevat daarna wat op de tak "download" moet komen.
# De sleutel hoort nooit in deze repo. Zonder die sleutel kunnen bestaande gebruikers niet meer updaten.
set -euo pipefail
key=$(realpath "$1"); notes=$(realpath "$2"); mkdir -p "$3"; out=$(realpath "$3")
cd "$(dirname "$0")"
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' app/Bureaustijl.csproj)
./bouw.sh
cp uitgave/Bureaustijl.exe "$out/Bureaustijl.exe"
cp uitgave/Bureaustijl.exe "$out/Bureaustijl-$version.exe"
body=$(mktemp); trap 'rm -f "$body"' EXIT
{ echo "$version"; sha256sum uitgave/Bureaustijl.exe | cut -d' ' -f1; cat "$notes"; } > "$body"
{ openssl dgst -sha256 -sign "$key" "$body" | base64 -w0; echo; cat "$body"; } > "$out/update.txt"
echo "Versie $version staat klaar in $out"
