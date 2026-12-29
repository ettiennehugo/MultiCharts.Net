#!/bin/bash
# Copies sandbox/_SW_04_MultiDayP.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# SW04_OFFMC hides the strategy class; the tests run the file's real _Sw04Rules and _Sw04Book. The NYSE / CME holiday rules are
# extracted for the linked _CmeSessionClock (the decision bar and the POC-exit bar, early closes included).
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_SW_04_MultiDayP.Strategy.CS" "$here/Generated/Sw04.cs"
rules() { awk -v tag="$2" '$0 ~ "// <calendar-rules "tag">" {on=1; next} $0 ~ "// </calendar-rules "tag">" {on=0} on' "$root/$1"; }
{ echo "using System; using System.Collections.Generic;"; echo "namespace PowerLanguage.Function {"
  echo "public sealed class _CmeHolidays {"; rules _CmeHolidays.Function.CS cme; echo "}"
  echo "public sealed class _NyseHolidays {"; rules _NyseHolidays.Function.CS nyse; echo "}"
  echo "}"; } > "$here/Generated/Calendars.cs"
