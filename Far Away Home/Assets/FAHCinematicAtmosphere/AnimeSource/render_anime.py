from fractions import Fraction
from pathlib import Path
import argparse
import math

import av
import numpy as np
from PIL import Image, ImageDraw, ImageFont

W, H, FPS, RATE = 1280, 720, 24, 48000
ROOT = Path(__file__).resolve().parent
FONT = Path("C:/Windows/Fonts")
REGULAR = ImageFont.truetype(str(FONT / "segoeui.ttf"), 25)
TITLE = ImageFont.truetype(str(FONT / "segoeuib.ttf"), 43)
RESAMPLE = Image.Resampling.BICUBIC
BLACK = Image.new("RGB", (W, H))


def quadrants(name, transparent=False):
    sheet = Image.open(ROOT / name).convert("RGBA" if transparent else "RGB")
    half_w, half_h = sheet.width // 2, sheet.height // 2
    for y in (0, half_h):
        for x in (0, half_w):
            inset = 0 if transparent else 3
            piece = sheet.crop((x + inset, y + inset, x + half_w - inset, y + half_h - inset))
            if transparent:
                bounds = piece.getchannel("A").point(lambda value: 255 if value > 24 else 0).getbbox()
                if not bounds:
                    raise ValueError(f"Missing transparent sprite in {name}")
                piece = piece.crop(bounds)
            yield piece


def saturated(value):
    return min(1.0, max(0.0, value))


def ease(value):
    t = saturated(value)
    return t * t * (3 - 2 * t)


def backdrop(art, zoom, pan_x, pan_y=0):
    source_height = min(art.height, art.width * H / W)
    half_h = source_height / (2 * zoom)
    half_w = half_h * W / H
    x = art.width / 2 + (art.width / 2 - half_w - 1) * pan_x
    y = art.height / 2 + (art.height / 2 - half_h - 1) * pan_y
    return art.transform((W, H), Image.Transform.EXTENT, (x-half_w, y-half_h, x+half_w, y+half_h),
                         resample=RESAMPLE).convert("RGBA")


def ripple(frame, t):
    # Move water from the horizon to foreground in depth-scaled horizontal bands.
    source = frame.copy()
    for y in range(222, H, 12):
        strength = (y - 222) / (H - 222)
        shift = round((2 + 7 * strength) * strength * math.sin(y * .035 + t * 4))
        end = min(y + 12, H)
        if shift > 0:
            frame.paste(source.crop((0, y, W-shift, end)), (shift, y))
        elif shift < 0:
            frame.paste(source.crop((-shift, y, W, end)), (0, y))


def composite(frame, actor, x, y, width, angle=0, waterline=None):
    height = max(1, round(width * actor.height / actor.width))
    actor = actor.resize((max(1, round(width)), height), Image.Resampling.LANCZOS)
    if angle:
        actor = actor.rotate(angle, resample=RESAMPLE, expand=True)
    left, top = round(x - actor.width / 2), round(y - actor.height / 2)
    if waterline is not None and top + actor.height > waterline:
        visible = min(actor.height, int(waterline) - top)
        if visible < 1:
            return
        actor = actor.crop((0, 0, actor.width, visible))
    frame.alpha_composite(actor, (left, top))


def caption(frame, line, opacity=255, title=False):
    layer = Image.new("RGBA", (W, H))
    draw = ImageDraw.Draw(layer)
    if title:
        x, y = 80, 80
        draw.rectangle((x, y, x + 52, y + 4), fill=(118, 226, 238, opacity))
        draw.text((x, y + 12), line, font=TITLE, fill=(251, 248, 236, opacity), stroke_width=1,
                  stroke_fill=(12, 20, 29, opacity))
    else:
        draw.text((W / 2, H - 94), line, anchor="mm", font=REGULAR, fill=(251, 248, 239, opacity),
                  stroke_width=3, stroke_fill=(12, 18, 26, opacity))
    frame.alpha_composite(layer)


def water_actors(frame, sprites, t):
    layer = Image.new("RGBA", (W, H))
    draw = ImageDraw.Draw(layer)
    for i in range(36):
        phase = (t * (.48 + i % 5 * .09) + i * .618) % 1
        x = int((i * 181 + 117 * phase) % W)
        y = 264 + (i * 61 % 425)
        size = 3 + i % 7 + (y - 264) * .024
        draw.line((x, y, x + size, y), (244, 231, 188, int(76 * math.sin(phase * math.pi) ** 6)), 2)
    frame.alpha_composite(layer)
    for index, (start, span, left, right, water, height, width) in enumerate((
        (.20, 1.68, 255, 739, 527, 224, 267),
        (.71, 1.66, 448, 914, 455, 177, 193),
        (2.51, 1.37, 741, 1097, 434, 141, 160),
    )):
        u = (t - start) / span
        x = left + (right - left) * saturated(u)
        if 0 <= u <= 1:
            y = water + 35 - height * 4 * u * (1 - u)
            angle = math.degrees(math.atan2(4 * height * (1 - 2 * u), right - left))
            composite(frame, sprites[index % 2], x, y, width, angle, water)
        splashes = Image.new("RGBA", (W, H))
        foam = ImageDraw.Draw(splashes)
        for hit, hit_x in ((start+.08, left+30), (start+span-.10, right-20)):
            elapsed = (t - hit) / .53
            if not 0 <= elapsed <= 1:
                continue
            alpha = int(226 * (1 - elapsed) ** .66)
            radius = 6 + 75 * elapsed
            foam.arc((hit_x-radius, water-radius*.23, hit_x+radius, water+radius*.23), 2, 355,
                     fill=(220, 252, 244, alpha), width=2)
            for i in range(13):
                vx = (i - 6) * (6 + i % 3)
                py = water - (19 + (i * 9) % 43) * 4 * elapsed * (1 - elapsed)
                px = hit_x + vx * elapsed
                foam.ellipse((px-2, py-2, px+2, py+2), fill=(230, 251, 247, alpha))
        frame.alpha_composite(splashes)


def beach_frame(boards, sprites, t):
    if t < 2.85:
        frame = backdrop(boards[0], 1.045 + t * .027, .62 - .42 * t, -.18)
        caption(frame, "HELIX SHORES", int(255 * ease((t - .45) / .5) * ease((2.8 - t) / .5)), title=True)
    elif t < 5.25:
        u = (t - 2.85) / 2.4
        frame = backdrop(boards[1], 1.026 + .064 * u, -.32 + .6 * u, -.12)
        if u > .23:
            caption(frame, "Maxime: Look. Just past the boardwalk.", int(255 * ease((u-.23)/.14)))
    elif t < 9.63:
        local = t - 5.25
        frame = backdrop(boards[2], 1.043 + .018 * local, -.2 + .11 * local)
        ripple(frame, local)
        water_actors(frame, sprites, local)
    else:
        u = (t - 9.63) / 3.57
        frame = backdrop(boards[3], 1.12 - .07 * u, .56 - .52 * u, .1)
        if .14 < u < .91:
            caption(frame, "Maxim: Let's stay a little longer.", int(255 * ease((u-.14)/.12) * ease((.91-u)/.12)))
    return frame


def speed_lines(frame, t, power):
    layer = Image.new("RGBA", (W, H))
    trail = ImageDraw.Draw(layer)
    for i in range(26):
        angle = i * 2.39996
        phase = (t * (1.6 + .12 * (i % 5)) + i * .618) % 1
        c, s = math.cos(angle), math.sin(angle)
        radius = 95 + 710 * phase
        length = 33 + 130 * phase * power
        x, y = 680 + radius * c, 357 + radius * s
        if .19 < phase < .96:
            trail.line((x, y, x + length * c, y + length * s),
                       fill=(176, 243, 255, int(120 * power * phase)), width=1 + (i % 7 == 0))
    frame.alpha_composite(layer)


def race_frame(boards, sprites, t):
    if t < 2.25:
        frame = backdrop(boards[0], 1.055 + .076 * t, -.6 + .58 * t, -.1)
        caption(frame, "HYPER RACING", int(255 * ease((t - .18) / .38) * ease((2.23-t) / .31)), title=True)
    elif t < 4.17:
        u = t - 2.25
        frame = backdrop(boards[1], 1.05 + .058 * u, -.38 + .27 * u, -.35)
        caption(frame, "Maxim: One clean lap. Then we push.", int(255 * ease(u / .35)))
    elif t < 7.17:
        u = t - 4.17
        frame = backdrop(boards[2], 1.04 + ease(u / 3) * .18, math.sin(u * 4) * .08, -.26)
        for i, delay in ((1, .41), (0, 0)):
            approach = ease((u - delay) / 1.9)
            launch = ease((u - 1.66 - delay) / 1.12)
            x = (925 if i else 342)
            x += (640 - x) * (.49 * approach + .46 * launch)
            y = 837 - approach * (322 if i else 287) - launch * (145 if i else 177)
            size = (450 if i else 511) * (1 -.43 * approach - .55 * launch)
            composite(frame, sprites[2 + i], x, y, max(30, size), -6 if i else 4)
        speed_lines(frame, u, ease((u - 1.82) / .6) * .77)
    else:
        u = t - 7.17
        frame = backdrop(boards[3], 1.08 + .135 * u, -.35 + .32 * u + math.sin(u * 22) * .09,
                         math.sin(u * 14) * .14)
        speed_lines(frame, u, .90)
    return frame


def envelope(duration, t):
    return np.minimum(1, t * 5) * np.minimum(1, (duration - t) * 3)


def soundtrack(kind, duration):
    t = np.arange(round(duration * RATE)) / RATE
    rng = np.random.default_rng(205 if kind == "beach" else 885)
    noise = rng.uniform(-1, 1, len(t))
    soft = np.convolve(noise, np.ones(24) / 24, mode="same")
    if kind == "beach":
        wave = .34 + .31 * np.sin(math.tau * .37 * t) + .19 * np.sin(math.tau * .23 * t + 1.4)
        mix = .23 * noise * wave + .32 * soft
        for when in (5.52, 6.02, 6.97, 7.52, 7.87, 9.06):
            local = np.maximum(0, t - when)
            mix += .24 * noise * (t >= when) * np.exp(-12 * local) * (1 - np.exp(-115 * local))
    else:
        beat = ((t * 2.18) % 1)
        kick = np.sin(math.tau * (24 * beat + 4 * (1 - np.exp(-9 * beat)))) * np.exp(-8 * beat)
        step = np.resize(np.array([55, 55, 65.4, 55, 73.4, 65.4, 49, 49]), len(t) // int(RATE/4.36) + 2)
        hz = step[np.floor(t * 4.36).astype(int)]
        phase = math.tau * np.cumsum(hz) / RATE
        bass = (np.sin(phase) + .28 * np.sin(phase * 2)) * np.exp(-4.3 * ((t * 4.36) % 1))
        throttle = np.clip((t - 4.05) / 2.8, 0, 1)
        engine = np.sin(math.tau * np.cumsum(63 + 181 * throttle ** 2) / RATE) * throttle
        mix = .21 * kick + .16 * bass + .11 * engine + (.11 + .17 * throttle) * soft
    return (mix * envelope(duration, t)).astype("float32")


def render(path, kind, boards, sprites, duration):
    video_frames = round(duration * FPS)
    duration = video_frames / FPS
    samples = soundtrack(kind, duration)
    draw_frame = beach_frame if kind == "beach" else race_frame
    with av.open(str(path), "w", options={"movflags": "+faststart"}) as output:
        video = output.add_stream("libx264", rate=FPS)
        video.width, video.height, video.pix_fmt = W, H, "yuv420p"
        video.options = {"preset": "fast", "crf": "19", "profile": "high"}
        audio = output.add_stream("aac", rate=RATE)
        audio.layout = "mono"
        audio.bit_rate = 96000
        audio_index = 0
        for index in range(video_frames):
            time = index / FPS
            frame = draw_frame(boards, sprites, time).convert("RGB")
            fade = min(ease(time / .48), ease((duration - time) / .4))
            if fade < 1:
                frame = Image.blend(BLACK, frame, fade)
            for packet in video.encode(av.VideoFrame.from_image(frame)):
                output.mux(packet)
            while audio_index < min(len(samples), (index + 1) * RATE / FPS):
                chunk = samples[audio_index:audio_index + 1024][None, :]
                sound = av.AudioFrame.from_ndarray(chunk, format="fltp", layout="mono")
                sound.sample_rate, sound.pts, sound.time_base = RATE, audio_index, Fraction(1, RATE)
                audio_index += sound.samples
                for packet in audio.encode(sound):
                    output.mux(packet)
        for stream in (video, audio):
            for packet in stream.encode():
                output.mux(packet)
    with av.open(str(path)) as output:
        assert (output.streams.video[0].width, output.streams.video[0].height) == (W, H)
        assert output.streams.video[0].frames == video_frames and output.streams.audio
        print(f"{path.name}: {video_frames} frames, {duration:.2f}s, H.264 and AAC", flush=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    sprites = list(quadrants("AnimatedActors.png", transparent=True))
    render(args.output / "HelixDolphins.mp4", "beach", list(quadrants("HelixBoards.png")), sprites, 13.20)
    render(args.output / "HyperRacingIntro.mp4", "race", list(quadrants("HyperRacingBoards.png")), sprites, 9.75)


if __name__ == "__main__":
    main()
