"""Generate a local Z-Image Turbo portrait for comparison with the game reveal."""

import argparse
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


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sketch", type=Path, help="Optional square PNG sketch for image-to-image.")
    parser.add_argument("--traits", default=DEFAULT_FEATURES, help="Natural-language portrait features.")
    parser.add_argument("--seed", type=int, default=7131)
    parser.add_argument("--port", type=int, default=8188)
    parser.add_argument("--size", type=int, help="Output width and height in pixels, divisible by 16.")
    parser.add_argument("--steps", type=int, default=8)
    parser.add_argument("--denoise", type=float, default=.82, help="Sketch-to-image denoising strength.")
    parser.add_argument("--weight-dtype", choices=("default", "fp8_e4m3fn"), default="default")
    parser.add_argument("--output", type=Path, required=True, help="Where to save the result PNG.")
    args = parser.parse_args()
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
        print(f"{args.output} ({time.monotonic() - start:.1f}s)")
        return
    raise TimeoutError(f"ComfyUI did not finish within 180 seconds: {prompt_id}")


if __name__ == "__main__":
    main()
