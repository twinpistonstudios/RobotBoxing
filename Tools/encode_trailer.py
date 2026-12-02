"""
Turns the frames recorded by the in-game TrailerDirector into an MP4 with music and crowd sound.

    <venv>/python Tools/encode_trailer.py <frames folder> <output.mp4>

Needs the imageio-ffmpeg package (pip install imageio-ffmpeg), which ships its own ffmpeg binary.
"""
import glob
import os
import subprocess
import sys

import imageio_ffmpeg

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
AUDIO = os.path.join(ROOT, "Assets", "Resources", "Audio")
FPS = 30


def main(frames_dir, out_path):
    frames = sorted(glob.glob(os.path.join(frames_dir, "frame_*.jpg")))
    if not frames:
        sys.exit("no frames in " + frames_dir)
    duration = len(frames) / FPS
    ff = imageio_ffmpeg.get_ffmpeg_exe()

    music = os.path.join(AUDIO, "BGM", "bgm_fight.wav")
    cheer = os.path.join(AUDIO, "SFX", "sfx_crowd_cheer.wav")
    bell = os.path.join(AUDIO, "SFX", "sfx_bell_single.wav")
    bell_ko = os.path.join(AUDIO, "SFX", "sfx_bell_ko.wav")
    heavy = os.path.join(AUDIO, "SFX", "sfx_hit_heavy.wav")

    # crowd swells at each venue change, a bell at the open, heavy hits sprinkled in, KO bell before the end card
    cheers = [3.8, 12.0, 20.5, 29.0, 37.0]
    hits = [6.5, 9.2, 14.8, 17.1, 23.4, 26.0, 33.5, 35.2]
    ko_at = max(0.0, duration - 7.5)

    inputs = ["-framerate", str(FPS), "-i", os.path.join(frames_dir, "frame_%05d.jpg"),
              "-stream_loop", "-1", "-i", music, "-i", bell]
    filters = ["[1:a]volume=0.85,atrim=0:{0:.2f}[m]".format(duration), "[2:a]adelay=300|300,volume=0.9[b]"]
    mix = ["[m]", "[b]"]
    idx = 3
    for i, t in enumerate(c for c in cheers if c < duration - 1):
        inputs += ["-i", cheer]
        filters.append("[{0}:a]adelay={1}|{1},volume=0.7[c{2}]".format(idx, int(t * 1000), i))
        mix.append("[c{0}]".format(i))
        idx += 1
    for i, t in enumerate(h for h in hits if h < duration - 1):
        inputs += ["-i", heavy]
        filters.append("[{0}:a]adelay={1}|{1},volume=0.8[h{2}]".format(idx, int(t * 1000), i))
        mix.append("[h{0}]".format(i))
        idx += 1
    inputs += ["-i", bell_ko]
    filters.append("[{0}:a]adelay={1}|{1}[k]".format(idx, int(ko_at * 1000)))
    mix.append("[k]")
    filters.append("{0}amix=inputs={1}:normalize=0,afade=t=out:st={2:.2f}:d=1.5,alimiter=limit=0.95[aout]".format("".join(mix), len(mix), max(0.0, duration - 1.6)))

    cmd = [ff, "-y"] + inputs + [
        # JPEG frames are full-range; convert to standard TV-range yuv420p so every player opens it.
        "-filter_complex", ";".join(filters + ["[0:v]scale=in_range=full:out_range=tv,format=yuv420p[vout]"]),
        "-map", "[vout]", "-map", "[aout]",
        "-c:v", "libx264", "-profile:v", "high", "-level", "4.1", "-preset", "slow", "-crf", "24",
        "-color_range", "tv", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709",
        "-c:a", "aac", "-ar", "48000", "-ac", "2", "-b:a", "192k", "-shortest", "-movflags", "+faststart",
        out_path,
    ]
    print("encoding", len(frames), "frames ({0:.1f}s) ->".format(duration), out_path)
    subprocess.run(cmd, check=True)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
