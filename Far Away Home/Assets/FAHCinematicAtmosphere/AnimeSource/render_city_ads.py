import argparse
from math import pi, sin
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

W, H = 320, 180
COLS, ROWS = 8, 6
ROOT = Path(__file__).resolve().parent
HEAD = ImageFont.truetype("C:/Windows/Fonts/segoeuib.ttf", 26)
SMALL = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 11)
ADS = (
    ("Canteen", "LUMEN CANTEEN", "HOT NOODLES  /  GLASS MERIDIAN", (255, 153, 82)),
    ("Phoenix", "PHOENIX GT", "TAKE THE LONG WAY", (102, 213, 255)),
    ("XR7", "XR-7 TANDEM", "TWO SEATS. ONE SKY.", (96, 249, 215)),
    ("HelixShores", "HELIX SHORES", "JET SKIS  /  BEACH RESORT", (255, 218, 114)),
)


def ease(k):
    k = max(0, min(1, k))
    return k*k*(3-2*k)


def frame(image, index, shot, title, note, tint):
    t = index / 8
    close = 2.25 <= t < 3.875
    zoom = 1.06 + (.24 if close else 0) + .09*ease(t/4)
    h = min(image.height, image.width*H/W)/(2*zoom)
    w = h*W/H
    x = image.width/2+(image.width/2-w)*(.36+.3*sin(t))
    y = image.height/2-(image.height/2-h)*.15
    art = image.transform((W,H),Image.Transform.EXTENT,(x-w,y-h,x+w,y+h),
                          resample=Image.Resampling.BICUBIC).convert("RGBA")
    overlay = Image.new("RGBA",(W,H))
    pen = ImageDraw.Draw(overlay)
    for i in range(9):
        phase = (t*(.45+.11*(i%4)) + i*.618)%1
        fade = sin(phase*pi)
        if shot == 0:
            steam = []
            for k in range(10):
                y = H*.56 - phase*40 - k*2.2
                x = W*.63 + (i-4)*7 + sin(t*2+k*.55+i)*4
                steam.append((x,y))
            pen.line(steam,fill=(255,223,192,int(fade*31)),width=2)
        else:
            length = (22+13*(i%3)) if shot != 3 else 7+i%4
            x = W*(1-phase) + (i%3)*24
            y = 42 + (i*29)%92
            if shot == 3:
                y = 96+(i*11)%45-phase*15
            pen.line((x,y,x+length,y-2),fill=(*tint,int(fade*65)),width=1)
    art.alpha_composite(overlay)
    plate=Image.new("RGBA",(W,H))
    pen=ImageDraw.Draw(plate)
    for py in range(88,H):
        pen.line((0,py,W,py),fill=(7,12,23,int(212*ease((py-88)/91))))
    reveal=max(.45,ease((t-.08)/.68))
    left=14-round(14*(1-reveal))
    pen.rectangle((left,124,left+26,126),fill=(*tint,255))
    pen.text((left,130),title,font=HEAD,fill=(246,251,255),stroke_width=1,stroke_fill=(9,17,32))
    pen.text((left,162),note,font=SMALL,fill=tint)
    if index in (18,31):
        pen.rectangle((0,0,W,H),fill=(*tint,39))
    art.alpha_composite(plate)
    return art.convert("RGB")


def make(output):
    sheet = Image.open(ROOT/"CityAdBoards.png").convert("RGB")
    halfw, halfh = sheet.width//2,sheet.height//2
    output.mkdir(parents=True,exist_ok=True)
    for i,(key,title,note,tint) in enumerate(ADS):
        x,y=i%2*halfw,i//2*halfh
        art=sheet.crop((x+3,y+3,x+halfw-3,y+halfh-3))
        atlas=Image.new("RGB",(W*COLS,H*ROWS))
        for index in range(COLS*ROWS):
            atlas.paste(frame(art,index,i,title,note,tint),(index%COLS*W,index//COLS*H))
        file=output/(key+".jpg")
        atlas.save(file,quality=91,subsampling=0,optimize=True)
        with Image.open(file) as check:
            assert check.size==(2560,1080)
        print(f"{key}: 48 frames, 6s",flush=True)


if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("output",type=Path)
    make(parser.parse_args().output)
