# Third-Party Notices

PodFlow is original native C# / WPF software licensed under the MIT License (see [LICENSE](LICENSE)), with the following third-party acknowledgments:

## 1. libgpod Hash58 Algorithm (`src/Database/ItunesDbHash58.cs`)
The iPod Classic / Nano Hash58 `iTunesDB` signing implementation in `src/Database/ItunesDbHash58.cs` is ported from `itdb_hash58.c` in `libgpod`, which is licensed under the 3-Clause BSD License:

> Copyright (C) 2007 Christophe Fergeau `<teuf@gnome.org>`
> Based on proof-of-concept code written by `wtbw`.
>
> Redistribution and use in source and binary forms, with or without modification, are permitted provided that the following conditions are met:
> 1. Redistributions of source code must retain the above copyright notice, this list of conditions and the following disclaimer.
> 2. Redistributions in binary form must reproduce the above copyright notice, this list of conditions and the following disclaimer in the documentation and/or other materials provided with the distribution.
> 3. The name of the author may not be used to endorse or promote products derived from this software without specific prior written permission.
>
> THIS SOFTWARE IS PROVIDED BY THE AUTHOR ``AS IS'' AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

## 2. FFmpeg (Optional External Binary in Portable Release)
Portable Windows releases bundle an unmodified `ffmpeg.exe` binary invoked as an external command-line process (`Process.Start`) for video/audio transcoding. FFmpeg is a trademark of Fabrice Bellard and is licensed under the LGPL/GPL - see https://ffmpeg.org/legal.html for license terms and full source code.

## 3. Trademarks
Apple, iPod, iPod Classic, iPod Nano, and iTunes are trademarks of Apple Inc. PodFlow is an independent open-source project and is not affiliated with, endorsed by, or supported by Apple Inc.
