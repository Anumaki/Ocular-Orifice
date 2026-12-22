# Ocular Orifice 1.5.4

## Build

Za ovu verziju pokreni `BUILD-v1.5.4.cmd`. Nakon uspešnog builda dobijaš `OcularOrifice.exe` i `OcularOrificeHost.exe`.

Za installer otvori `installer\OcularOrifice.iss` u Inno Setup 6 i izaberi **Build → Compile**. Installer izlazi kao `dist\release\Ocular-Orifice-1.5.4-Setup.exe`.

## Novo u 1.5.4

- yt-dlp bira svoje aktuelne podrazumevane klijente; aplikacija više ne forsira mweb.
- Izbor uključuje kvalitetnije formate sa već spojenim videom i zvukom.
- Best eksplicitno daje prednost rezoluciji.
- Pojedinačni video sa neočekivano niskom rezolucijom traži potvrdu (podrazumevano Ne).
- Pojedinačno preuzimanje koristi tačno proverene ID-jeve formata; nema tihog novog izbora.
- Provera završenog pojedinačnog videa obuhvata i širinu i visinu.
- Automatska provera komponenti je dnevna i koristi isto zaključavanje kao ručna provera/preuzimanje.

GitHub Actions kompajlira i testira aplikaciju i installer na Windowsu. Posle provere objavljuje release i ažurira `latest.json` za postojeći updater. Detalji: `RELEASE-NOTES.md`.

## Ranije: novo u 1.5.2

- bgutil koristi zaseban Deno keš; popravka ponovo pravi i zavisnosti i keš
- greška pri upisu prikazuje stvarnu putanju i razlog, uz izbor drugog foldera
- ako čuvanje završenog fajla ne uspe, može se otvoriti privremeni folder ili sačuvati fajl na drugom mestu bez novog downloada
- nove poruke i recovery prozori prevedeni su na engleski, srpski, španski i francuski
- pri alternativnom čuvanju opcioni titlovi/opis se preskaču, uz obaveštenje

## Postojeće funkcije

- bgutil radi kao lokalni HTTP servis na `127.0.0.1:4416` dok je aplikacija otvorena
- preflight sa `--check-formats` potvrđuje format pre single-video downloada
- `Best` bira najbolji video + najbolji audio; MP4 je finalni kontejner, a ne ograničenje kvaliteta
- ako PO-token nije potvrđen, download se prekida umesto tihog 360p fallback-a
- single download prvo ide u privremeni staging folder, proverava se preko ffprobe-a i tek onda postaje finalni fajl
- postojeći dobar fajl se ne briše dok nova verzija nije kompletno skinuta i proverena
- tehnički log je sakriven po defaultu; `Detalji` ga otvara, a `Kopiraj log` kopira ceo log
- glavni ekran prikazuje samo bitne informacije, npr. rezoluciju, codec, fps, audio i yt-dlp format ID
- installer zadržava browser-integration `RunOnceId` fix

Diskretan potpis u aplikaciji: **VibeCoded by Milan Petković**.

---

# Ocular Orifice 1.3

Portable Windows YouTube downloader zasnovan na **yt-dlp nightly + Deno + bgutil PO-token provider + FFmpeg**, sa auto-preview-om, playlist selekcijom i Chrome/Edge integracijom.

## Novo u 1.3

### 1. UI makeover
- veći 16:9 thumbnail
- jasni badge-evi `VIDEO`, `SHORT`, `PLAYLIST`
- čistiji raspored i veći glavni Download button
- progress prikazuje procenat, brzinu i ETA kada ih yt-dlp pošalje
- White / Dark tema
- About prozor sa stanjem komponenti

### 2. Playlist UX
- `/playlist?...` automatski uključuje `Cela plejlista`
- `watch?v=...&list=...` po defaultu ostaje jedan video; checkbox uključuje celu plejlistu
- playlist preview prikazuje listu stavki sa checkbox-ovima
- `Sve`, `Ništa` i `Od / Do -> Primeni opseg`
- proizvoljno čekirane stavke se kompresuju u yt-dlp `--playlist-items` specifikaciju
- output: `001 - Naslov [ID].ext`, `002 - ...`

### 3. Download opcije
**Format:** `Video · MP4`, `Audio · WAV`, `Audio · MP3`.

**Video kvalitet:**
- `MP4 Editing` — preferira H.264 + AAC, praktično za Premiere / After Effects
- `Best`
- `1080p`
- `720p`

### 4. Podešavanja
Podešavanja se čuvaju u `settings.json` pored aplikacije:
- podrazumevani download folder
- White / Dark tema
- pamćenje poslednjeg Video/Audio režima i kvaliteta
- dužina naziva fajla (48–180)
- titlovi on/off
- `.description` on/off
- auto-preview on/off
- dnevna automatska provera komponenti on/off

Stari `folder.txt` i `theme.txt` se čitaju pri migraciji ako `settings.json` još ne postoji.

### 5. Portable build / update
- `Ažuriraj komponente` proverava yt-dlp, Deno, FFmpeg i bgutil i preuzima samo ono što nije aktuelno
- ako je portable runtime već pripremljen, opciona automatska provera radi najviše jednom dnevno
- `BUILD-PORTABLE.cmd` radi build + test + pravi `dist\Ocular-Orifice-1.3-portable-win64.zip`
- portable ZIP ne zahteva Python ni Git na računaru korisnika; runtime se bootstrapuje u lokalni `bin` / `provider`

## Preview
Preview kreće automatski nakon kratkog debounce-a. Za običan YouTube video/Short aplikacija prvo pokušava brzi YouTube oEmbed preview (naslov, kanal, thumbnail), pa zatim dopunjava detalje preko yt-dlp-a. Playlist preview koristi `--flat-playlist`.

Ako je auto-preview isključen u Settings, dugme `Preview` ostaje dostupno ručno.

## YouTube download pipeline

```text
yt-dlp nightly
    ↓
podrazumevani klijenti aktuelnog yt-dlp-a
    ↓
bgutil PO-token provider
    ↓
Deno generation script
    ↓
YouTube video/audio streams
    ↓
FFmpeg merge / conversion
```

Aplikacija po potrebi priprema:
- `bin\yt-dlp.exe`
- `bin\deno.exe`
- `bin\ffmpeg.exe` / `ffprobe.exe`
- `bin\yt-dlp-plugins\bgutil-ytdlp-pot-provider.whl`
- `provider\server\...`

## Browser integracija
1. Pokreni `Install-Browser-Integration.cmd`.
2. Chrome: `chrome://extensions` → Developer mode → Load unpacked → `browser-extension`
3. Edge: `edge://extensions` → Developer mode → Load unpacked → `browser-extension`

Klik na Ocular Orifice ikonicu na YouTube stranici šalje trenutni tab URL lokalnom `OcularOrificeHost.exe`, koji pokreće ili aktivira glavni `OcularOrifice.exe`. URL se automatski popunjava i preview kreće bez copy/paste-a.

`ocularorifice://` protokol se registruje kao fallback.

## Build
Windows 10/11 x64 + .NET Framework 4.8:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

ili `BUILD-v1.3.cmd`.

Za finalni portable ZIP pokreni `BUILD-PORTABLE.cmd`. To radi build, test suite i kreira `dist\Ocular-Orifice-1.3-portable-win64.zip`.

## Test

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\test.ps1
```

Realni bootstrap test:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\test.ps1 --bootstrap
```

## Privatnost
Nema telemetrije. URL ide yt-dlp-u/YouTube-u, a thumbnail se učitava direktno sa URL-a koji extractor/oEmbed vrati. Podešavanja ostaju lokalno pored aplikacije.


## Existing file handling

Ako single video ili audio već postoji, Ocular Orifice nudi **Zameni / Preskoči / Otkaži**. Nova verzija se prvo preuzima u privremeni staging folder i proverava; postojeći finalni fajl se menja tek kada je novi fajl uspešno završen i validiran. Plejliste i dalje preskaču postojeće stavke po standardnom yt-dlp ponašanju.

## Ažuriranje aplikacije (1.5.2)

Updater koristi `update-source.txt`, koji treba da sadrži javni HTTPS URL do `latest.json` manifesta. Pogledaj `UPDATE-SERVER-GUIDE.txt` i `latest.example.json` pre finalnog release builda.

Ko-fi dugme u `O programu` otvara: https://ko-fi.com/U8N527ILZX

- Provider replacement preserves the previous server directory and attempts to restore it if setup fails. The matching plugin is replaced only after server verification.
