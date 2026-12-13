"""Compile the approved transparent building art into native ONI animation."""
from pathlib import Path
import argparse
import subprocess
import xml.etree.ElementTree as ET

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
NAME = "baiye_recirculating_lavatory"
PIXELS_PER_TILE = 256
GAME_SCALE = 100 / PIXELS_PER_TILE
WIDTH = 2 * PIXELS_PER_TILE
HEIGHT = 3 * PIXELS_PER_TILE
WATER_LEVELS = 25


def layer(name):
    return Image.open(ROOT / 'art' / 'capsule-layers' / (name + '.png')).convert('RGBA')


def build(compiler):
    subprocess.run(["node", str(ROOT / "tools" / "capsule.cjs")],check=True)
    body = Image.open(ROOT / "art" / "capsule-dry.png").convert("RGBA")
    assert body.size == (1024, 1536)
    source_bounds = (0, 0, *body.size)
    cropped = body.copy()
    cropped.thumbnail((WIDTH - 8, HEIGHT - 12), Image.Resampling.LANCZOS)
    width, height = cropped.size
    bottom_offset = 0
    x = (WIDTH - width) // 2
    y = HEIGHT - height - bottom_offset

    body.alpha_composite(layer("plumbing"))
    body.alpha_composite(layer("sill"))
    cropped = body.resize((width,height),Image.Resampling.LANCZOS)
    dest = ROOT / "dist" / "capsule"
    dest.mkdir(parents=True,exist_ok=True)
    effects = ["intake","exhaust","filtration","rotor","recycle","washjet","swirl"]
    def preview(kg, active=(), frame=0, sand=4):
        art = body.copy()
        for key in [f"water_{min(kg,10):02d}"]+([f"water_{kg:02d}"] if kg>10 else [])+["reserve_mark_10",f"sand{sand}"]:
            art.alpha_composite(layer(key))
        for key in active:
            art.alpha_composite(layer(key if key in ("step","privacy") else f"{key}_{frame}"))
        canvas=Image.new("RGBA",(WIDTH,HEIGHT))
        canvas.alpha_composite(art.resize((width,height),Image.Resampling.LANCZOS),(x,y))
        return canvas
    preview(17).save(ROOT / "art" / "game-preview.png")
    for kg in (0,5,9,10,17,24):
        preview(kg,sand=round(kg*5/24)).save(dest/f"level-{kg}.png")
    lift=[preview(17,["shutter"],i) for i in range(16)]
    lift[-1].save(dest/"privacy.png")
    seq=lift+[lift[-1]]*16+lift[::-1]+[lift[0]]*10
    seq[0].save(dest/"privacy.gif",save_all=True,append_images=seq[1:],duration=50,loop=0,disposal=2)
    for name, active in {"flush":["swirl"],"washing":["washjet","step"],
                         "filtering":effects[2:5],"simultaneous":effects[2:6]+["step"],
                         "input":["intake"],"output":["exhaust"]}.items():
        frames=[preview(17,active,i) for i in range(16)]
        frames[3].save(dest/(name+".png"))
        frames[0].save(dest/(name+".gif"),save_all=True,append_images=frames[1:],duration=70,loop=0,disposal=2)

    directory = ROOT / "art" / "capsule-scml-040"
    directory.mkdir(exist_ok=True)
    output = ROOT / "anim" / "assets" / NAME
    output.mkdir(parents=True, exist_ok=True)

    root = ET.Element("spriter_data", scml_version="1.0", generator=NAME)
    folder = ET.SubElement(root, "folder", id="0")
    entity = ET.SubElement(root, "entity", id="0", name=NAME)
    count = 0

    def file_and_pose(name, art, center_x, center_y):
        nonlocal count
        filename = name + ".png"
        art.save(directory / filename)
        file_id = str(count)
        count += 1
        ET.SubElement(folder, "file", id=file_id, name=filename, width=str(art.width),
                      height=str(art.height), pivot_x=".5", pivot_y=".5")
        return {"folder": "0", "file": file_id, "x": str(center_x), "y": str(center_y),
                "scale_x": str(GAME_SCALE), "scale_y": str(GAME_SCALE)}

    sprite_pose = file_and_pose("body_0", cropped, 0, (height / 2 + bottom_offset) * GAME_SCALE)
    icon = preview(17)
    icon.thumbnail((120, 120), Image.Resampling.LANCZOS)
    icon_pose = file_and_pose("ui_0", icon, 0, 50)
    clips = {"off":1,"on":1,"place":1,"using":1,"active":16,"flush":16,"raising":16,"lowering":16,"ui":1}
    def register(symbol, index=0, moving=False):
        scale=2 if moving and symbol in ("intake","recycle","filtration") else 1
        art=layer(f"{symbol}_{index}" if moving else symbol).resize((width//scale,height//scale),Image.Resampling.LANCZOS)
        left,top,right,bottom=art.getchannel("A").getbbox()
        pose=file_and_pose(f"{symbol}_{index}",art.crop((left,top,right,bottom)),
            (x+(left+right)*scale/2-WIDTH/2)*GAME_SCALE,(HEIGHT-y-(top+bottom)*scale/2)*GAME_SCALE)
        pose["scale_x"]=pose["scale_y"]=str(GAME_SCALE*scale)
        return pose
    fixed={k:[register(k)] for k in [f"water_{i:02d}" for i in range(25)]+
           ["reserve_mark_10"]+[f"sand{i}" for i in range(6)]}
    moving={k:[register(k,i,True) for i in range(16)] for k in effects}
    moving["step"]=[register("step")]
    panels=[register("shutter",i,True) for i in range(16)]
    for number,(name,frames) in enumerate(clips.items()):
        interval=50 if name in ("raising","lowering") else 67
        clip=ET.SubElement(entity,"animation",id=str(number),name=name,length=str(frames*interval),
                           interval=str(interval),looping=str(name not in ("flush","raising","lowering")).lower())
        mainline=ET.SubElement(clip,"mainline")
        tracks={"ui":[icon_pose]} if name=="ui" else {"body":[sprite_pose]}
        if name=="raising": tracks={"shutter":panels}
        elif name=="lowering": tracks={"shutter":panels[::-1]}

        elif name not in ("ui","place"): tracks.update(fixed)
        if name in ("active","flush"): tracks.update({k:v for k,v in moving.items() if k!="swirl" or name=="flush"})
        timelines=[ET.SubElement(clip,"timeline",id=str(i),name=k) for i,k in enumerate(tracks)]
        for f in range(frames):
            stamp=str(f*interval)
            main=ET.SubElement(mainline,"key",id=str(f),time=stamp)
            for i,poses in enumerate(tracks.values()):
                ET.SubElement(main,"object_ref",id=str(i),timeline=str(i),key=str(f),z_index=str(i))
                key=ET.SubElement(timelines[i],"key",id=str(f),time=stamp,curve_type="instant")
                ET.SubElement(key,"object",**poses[f%len(poses)])

    scml = directory / (NAME + ".scml")
    ET.indent(root)
    ET.ElementTree(root).write(scml, encoding="utf-8", xml_declaration=True)
    subprocess.run([str(compiler), "kanim", str(scml), "-o", str(output)], check=True)
    print(f"Capsule sprite: {width} × {height} px inside {WIDTH} × {HEIGHT} px; {len(clips)} clips")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--kanimal", required=True, type=Path)
    build(parser.parse_args().kanimal)

