OCULAR ORIFICE 1.5.4
==================

1. Pokreni Ocular Orifice iz Start menija ili Desktop shortcut-a.
2. Nalepi YouTube video / Shorts / playlist URL.
3. Izaberi Video MP4 ili Audio WAV/MP3 i kvalitet.
4. Klikni DOWNLOAD.

Pri prvom downloadu aplikacija automatski preuzima potrebne komponente (yt-dlp, Deno, FFmpeg i PO-token provider). To može potrajati nekoliko minuta samo prvi put.

BROWSER DUGME (opciono)
-----------------------
Installer registruje lokalni browser bridge. Da bi se pojavilo dugme u Chrome/Edge-u:

Edge:
  1. Otvori edge://extensions
  2. Uključi Developer mode
  3. Klikni Load unpacked
  4. Izaberi folder:
     %LOCALAPPDATA%\Programs\Ocular Orifice\browser-extension

Chrome:
  1. Otvori chrome://extensions
  2. Uključi Developer mode
  3. Klikni Load unpacked
  4. Izaberi isti browser-extension folder

Nakon toga, na YouTube stranici klik na Ocular Orifice ikonicu šalje trenutni URL direktno u aplikaciju.

NAPOMENA
--------
Aplikacija nema telemetriju niti cloud nalog. URL i metadata idu servisima potrebnim za YouTube download.


## Existing file handling

Ako single video ili audio već postoji, Ocular Orifice nudi Zameni / Preskoči / Otkaži. Kod zamene, nova verzija se prvo kompletno preuzima i proverava u privremenom folderu; tek tada zamenjuje postojeći fajl. Plejliste preskaču postojeće stavke po standardnom yt-dlp ponašanju.
