"""Offline regression tests using yt-dlp's actual selector and sort implementation.

Generate selectors with Tests.exe --format-selectors > selectors.txt first.
Run: python tests/format_selection.py selectors.txt (requires yt-dlp).
No media downloads, JavaScript execution, or network requests.
"""
import copy
import sys
from pathlib import Path
from yt_dlp import YoutubeDL

selectors = {}
for line in Path(sys.argv[1]).read_text(encoding='utf-8-sig').splitlines():
    preset, selector, sort = line.split('|')
    selectors[preset] = (selector, sort.split(','))

def video(fid, width, height, audio=False, codec='avc1.640028'):
    return dict(format_id=fid, width=width, height=height, fps=25,
                vcodec=codec, acodec='mp4a.40.2' if audio else 'none',
                ext='mp4', url='https://example.invalid/'+fid+'.mp4')

def audio():
    return dict(format_id='audio', vcodec='none', acodec='mp4a.40.2',
                ext='m4a', abr=128, url='https://example.invalid/audio.m4a')

def check(name, preset, formats, expected):
    selector, sort = selectors[preset]
    with YoutubeDL(dict(quiet=True, no_warnings=True, simulate=True,
                        format=selector, format_sort=sort)) as ydl:
        result = ydl.process_ie_result(dict(id='fixture', title=name,
            formats=copy.deepcopy(formats)), download=False)
    assert result['format_id'] == expected, (name, result['format_id'], expected)
    print('PASS', name, result['format_id'])

check('Combined HD beats separate low-resolution stream', 'Best',
      [video('low',600,272), video('hd',1920,1080,True), audio()], 'hd')
check('Editing mode also keeps combined HD', 'MP4 Editing',
      [video('low',600,272), video('hd',1920,1080,True), audio()], 'hd')
check('Separate HD video merges with audio', 'Best',
      [video('low',600,272,True),video('hd',1920,1080),audio()], 'hd+audio')
check('1080p cap selects cropped 1920x818', '1080p',
      [video('fhd',1920,818),video('uhd',3840,1634),audio()], 'fhd+audio')
check('720p cap selects cropped 1280x544', '720p',
      [video('hd',1280,544),video('fhd',1920,818),audio()], 'hd+audio')
check('Resolution precedes H264 preference', 'MP4 Editing',
      [video('h264',1920,1080),video('av1',3840,2160,codec='av01.0.12M.08'),audio()], 'av1+audio')
check('H264 is preferred at equal resolution', 'MP4 Editing',
      [video('h264',1920,1080),video('av1',1920,1080,codec='av01.0.08M.08'),audio()], 'h264+audio')
check('Legitimate low-resolution source remains selectable for confirmation', 'Best',
      [video('low',600,272,True)], 'low')
