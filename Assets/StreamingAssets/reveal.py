"""Generate a local Z-Image Turbo portrait for comparison with the game reveal."""

import argparse
import os
import subprocess
import sys
import zlib
import json
from pathlib import Path
import time
from urllib.error import HTTPError
from urllib.parse import urlencode
from urllib.request import Request, urlopen
from uuid import uuid4


STYLE = (
    "Centered frontal portrait with the whole head visible on a clean cream background. "
    "Retro shojo mystery graphic novel, deep navy outlines, sharp two-tone shadows, "
    "dark wine and periwinkle color flats, rose-red rim lighting and offset-print grain."
)
DEFAULT_FEATURES = (
    "Chin-length burgundy bob, diagonally swept bangs, half-closed eyes, "
    "downturned mouth, plain cheeks with no facial marks."
)


def request(base_url, path, data=None, content_type="application/json"):
    http_request = Request(
        base_url + path, data=data, headers={"Content-Type": content_type}
    )
    try:
        with urlopen(http_request, timeout=20) as response:
            return response.read()
    except HTTPError as error:
        detail = error.read().decode("utf-8", errors="replace")
        raise RuntimeError(f"{path}: HTTP {error.code} {detail}") from error


def upload_sketch(base_url, sketch):
    boundary = uuid4().hex
    name = f"sister-sketch-{boundary}.png"
    payload = (
        f"--{boundary}\r\n"
        f'Content-Disposition: form-data; name="image"; filename="{name}"\r\n'
        "Content-Type: image/png\r\n\r\n"
    ).encode() + sketch.read_bytes() + f"\r\n--{boundary}--\r\n".encode()
    result = request(base_url, "/upload/image", payload, f"multipart/form-data; boundary={boundary}")
    return json.loads(result)["name"]


def node(kind, **inputs):
    return {"class_type": kind, "inputs": inputs}


def workflow(feature_description, sketch_name, seed, *, size=None, steps=8, denoise=.82, weight_dtype="default"):
    base_description = " " + feature_description.strip() + " " + STYLE
    size = size or (512 if sketch_name else 576)
    if sketch_name:
        prompt = "Turn this sketch into finished color artwork. Keep every drawn trait." + base_description
        latent = node("VAEEncode", pixels=["11", 0], vae=["3", 0])
    else:
        prompt = "Finished color portrait." + base_description
        latent = node("EmptySD3LatentImage", width=size, height=size, batch_size=1)

    graph = {
        "1": node("UNETLoader", unet_name="z_image_turbo_bf16.safetensors", weight_dtype=weight_dtype),
        "2": node("CLIPLoader", clip_name="qwen_3_4b.safetensors", type="lumina2", device="default"),
        "3": node("VAELoader", vae_name="ae.safetensors"),
        "4": node("CLIPTextEncode", text=prompt, clip=["2", 0]),
        "5": node("ConditioningZeroOut", conditioning=["4", 0]),
        "6": latent,
        "7": node("ModelSamplingAuraFlow", model=["1", 0], shift=3),
        "8": node(
            "KSampler", seed=seed, steps=steps, cfg=1.0, sampler_name="res_multistep",
            scheduler="simple", denoise=denoise if sketch_name else 1.0,
            model=["7", 0], positive=["4", 0], negative=["5", 0], latent_image=["6", 0],
        ),
        "9": node("VAEDecode", samples=["8", 0], vae=["3", 0]),
        "10": node("SaveImage", images=["9", 0], filename_prefix="SisterLocalModelComparison"),
    }
    if sketch_name:
        graph["11"] = node(
            "ImageScale", image=["12", 0], upscale_method="lanczos", width=size, height=size, crop="center"
        )
        graph["12"] = node("LoadImage", image=sketch_name)
    return graph


PORT = int(os.environ.get('SISTER_PORT', '18291'))
ROOT = Path(sys.executable).parents[3]

def ensure_server():
    root = ROOT / "runtime"
    root.mkdir(parents=True, exist_ok=True)
    home = Path(sys.executable).parents[2]
    url = f"http://127.0.0.1:{PORT}"
    def ready():
        try:
            return "system" in json.loads(request(url, "/system_stats"))
        except OSError:
            return False
    if ready():
        return
    config = root / "game-models.yaml"
    config.write_text("game:\n  base_path: " + json.dumps((ROOT / "models").as_posix()) +
                      "\n  diffusion_models: .\n  text_encoders: .\n  vae: .\n", encoding="utf8")
    args = [sys.executable, "main.py", "--listen", "127.0.0.1", "--port", str(PORT),
            "--disable-all-custom-nodes", "--disable-api-nodes", "--disable-auto-launch",
            "--extra-model-paths-config", str(config)]
    for folder in ("user", "input", "output"):
        (root / folder).mkdir(exist_ok=True)
        args.extend(["--" + folder + "-directory", str(root / folder)])
    with (root / "game-server.log").open("ab") as log:
        server = subprocess.Popen(args, cwd=home, stdout=log, stderr=log,
                                  stdin=subprocess.DEVNULL, creationflags=subprocess.CREATE_NO_WINDOW)
    for _ in range(100):
        if ready():
            return
        if server.poll() is not None:
            break
        time.sleep(.5)
    raise RuntimeError("ComfyUI unavailable, see game-server.log")


TRAITS = {
    "hair_side": "chin-length bob with side-swept bangs", "hair_long": "long straight hair with blunt bangs",
    "hair_twin": "twin ponytails", "hair_pony": "high ponytail", "hair_bun": "high hair bun",
    "eye_sleepy": "half-closed eyes", "eye_wide": "wide round eyes", "eye_glasses": "round glasses",
    "eye_square": "square glasses", "eye_sun": "dark sunglasses",
    "mouth_frown": "downturned mouth", "mouth_o": "small O-shaped mouth",
    "mouth_fang": "smiling showing one pointed fang", "mouth_laugh": "laughing", "mouth_pout": "pouting lips",
    "mark_star": "one star on the cheek on viewer's left", "mark_mole": "one beauty mark under eye on viewer's right",
    "mark_freckles": "freckles on both cheeks",
}

def isolate_head(path):
    from PIL import Image
    import numpy as np
    from scipy import ndimage
    image = Image.open(path).convert("RGB")
    rgb = np.asarray(image)
    # Remove only pale paper connected to an edge. Preserve enclosed skin and eyes.
    paper = rgb.min(axis=2) > 174
    edge = np.zeros_like(paper)
    edge[[0, -1], :] = True
    edge[:, [0, -1]] = True
    bg = ndimage.binary_propagation(edge & paper, mask=paper)
    # Game portraits are 384 square. Locate the V of the jaw, ignoring the mouth
    # and collar by requiring a broad light area immediately above both sides.
    h, w = paper.shape
    light = rgb.mean(axis=2)
    dark = ndimage.minimum_filter1d(light, 7, axis=0)
    offsets = np.arange(-31, 32)
    best = (-1, w // 2, 283)
    for slope in (.48, .67, .86):
        rows = np.arange(231, 320)[:, None] - np.rint(abs(offsets) * slope).astype(int)
        for cx in range(w // 2 - 16, w // 2 + 17):
            cols = cx + offsets
            score = (light[rows-10, cols] - dark[rows, cols]).mean(axis=1)
            score -= .45 * abs(cx - w // 2)
            k = score.argmax()
            best = max(best, (score[k], cx, 231 + k))
    confidence, cx, chin = best
    if confidence < 40:
        cx, chin = w // 2, 283
    # Register the chin to the fixed blouse. The body neck starts at row 318
    # in this texture. Keep hair separate from the pale neck and shoulders.
    scale = min(1.12, 303 / chin)
    y, x = np.indices((h, w))
    dx = abs(x - 192)
    sy = (y - 303) / scale + chin
    sx = (x - 192) / scale + cx
    rgba = np.dstack((rgb, (~bg).astype(np.uint8) * 255))
    layer = np.stack([ndimage.map_coordinates(c, (sy, sx), order=1)
                      for c in rgba.transpose(2, 0, 1)], axis=-1)
    # Preserve the source jaw shadow, then blend into the skin at the collar.
    neck = (dx <= 44 - np.clip((325-y)*.10, 0, 5)) & (y >= 305 - dx*.52) & (y < 344)
    skin = np.array([255, 222, 194]) - np.clip((322-y + dx*.24)/24, 0, 1)[...,None] * [18, 75, 65]
    blend = np.clip((y-306+dx*.46)/14, 0, 1)
    blend[layer[:,:,3] == 0] = 1
    layer[neck,:3] = (layer[:,:,:3]*(1-blend[:,:,None]) + skin*blend[:,:,None])[neck]
    layer[neck,3] = np.clip((344-y[neck])/14, 0, 1)*255
    # Clip shoulders along a curve, retaining dark hair on either side.
    hair = (layer[:,:,:3].min(axis=2) < 114) & (dx > 36) & (layer[:,:,3] > 0)
    thick = ndimage.binary_opening(hair, iterations=4)
    hair &= ndimage.maximum_filter(thick, size=7)
    # Bridge narrow gaps between long hair and the neck, without restoring
    # the thin shoulder strokes that were removed above.
    bridge = (dx < 50) & (y < 332) & (y >= 305 - dx*.52) & ~neck
    bridge &= ndimage.maximum_filter(hair, size=(1, 13)) & ~hair
    layer[bridge] = [24, 13, 51, 255]
    hair |= bridge
    end = np.maximum(314 - .50*dx, 270)
    tips = 378 - .006*(dx-76)**2 + 6*np.sin(x*.23)
    fade = np.clip((np.where(hair, tips, end)-y)/7, 0, 1)
    layer[~neck,3] = (layer[:,:,3]*fade)[~neck]
    layer[:,:,3] = ndimage.gaussian_filter(layer[:,:,3], .65)
    Image.fromarray(layer).save(path)


def main():
    if sys.argv[1:] == ["--warm"]:
        ensure_server()
        return
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sketch", type=Path, help="Optional square PNG sketch for image-to-image.")
    parser.add_argument("--traits", default=DEFAULT_FEATURES, help="Natural-language portrait features.")
    parser.add_argument("--game", help="Comma-separated visual findings from the player's sketch")
    parser.add_argument("--seed", type=int, default=7131)
    parser.add_argument("--port", type=int, default=8188)
    parser.add_argument("--size", type=int, help="Output width and height in pixels, divisible by 16.")
    parser.add_argument("--steps", type=int, default=8)
    parser.add_argument("--denoise", type=float, default=.82, help="Sketch-to-image denoising strength.")
    parser.add_argument("--weight-dtype", choices=("default", "fp8_e4m3fn"), default="default")
    parser.add_argument("--output", type=Path, required=True, help="Where to save the result PNG.")
    args = parser.parse_args()
    if args.game:
        ensure_server()
        args.port, args.size, args.steps, args.denoise, args.weight_dtype = PORT, 384, 6, .89, "fp8_e4m3fn"
        args.seed = zlib.crc32(args.sketch.read_bytes())
        args.traits = "Elegant young woman, dramatic anime cover illustration, glossy burgundy hair, " + ", ".join(
            TRAITS[key] for key in args.game.split(",") if key in TRAITS) + "."
    if args.sketch and (not args.sketch.is_file() or args.sketch.suffix.lower() != ".png"):
        parser.error("--sketch must point to a PNG file")
    if args.size is not None and (not 256 <= args.size <= 1024 or args.size % 16):
        parser.error("--size must be a multiple of 16 between 256 and 1024")
    if not 1 <= args.steps <= 50:
        parser.error("--steps must be between 1 and 50")
    if not 0 < args.denoise <= 1:
        parser.error("--denoise must be greater than zero and at most one")

    base_url = f"http://127.0.0.1:{args.port}"
    sketch_name = upload_sketch(base_url, args.sketch) if args.sketch else None
    graph = workflow(
        args.traits, sketch_name, args.seed,
        size=args.size, steps=args.steps, denoise=args.denoise, weight_dtype=args.weight_dtype,
    )
    start = time.monotonic()
    if args.game:
        graph["10"] = node("PreviewImage", images=["9", 0])
    payload = json.dumps({"prompt": graph}).encode()
    submitted = json.loads(request(base_url, "/prompt", payload))
    prompt_id = submitted["prompt_id"]
    while time.monotonic() - start < 180:
        status = json.loads(request(base_url, f"/history/{prompt_id}")).get(prompt_id)
        if status is None:
            time.sleep(0.5)
            continue
        images = status.get("outputs", {}).get("10", {}).get("images")
        if not images:
            raise RuntimeError(f"ComfyUI did not produce an image for {prompt_id}: {status.get('status')}")
        args.output.write_bytes(request(base_url, "/view?" + urlencode(images[0])))
        if args.game:
            isolate_head(args.output)
            local_input = ROOT / "runtime" / "input"
            if Path(sketch_name).name == sketch_name and sketch_name.startswith("sister-sketch-"):
                (local_input / sketch_name).unlink(missing_ok=True)
        print(f"{args.output} ({time.monotonic() - start:.1f}s)")
        return
    raise TimeoutError(f"ComfyUI did not finish within 180 seconds: {prompt_id}")


if __name__ == "__main__":
    main()

