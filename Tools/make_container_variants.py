# Перекраска альбедо контейнера в бледно-красный/бледно-зелёный.
# Логика: яркость оригинала -> градиент тень/блик целевого цвета,
# рельеф (ребра, двери, потертости) сохраняется.

import numpy as np
from PIL import Image

SRC = r"C:\tmp\loadout\albedo\albedo_0.png"
OUT_DIR = r"C:\Users\Alex Vesnov\Documents\Kimi\Workspaces\Superhero survivors\SurvivorsStarterKit\Objects\Models\Environment\Harbor_Block2"

# тень -> блик, подобраны как выцветшая портовая краска
VARIANTS = {
    "container_red":    ((0.44, 0.17, 0.14), (0.87, 0.64, 0.57)),
    "container_green":  ((0.21, 0.33, 0.19), (0.64, 0.76, 0.57)),
}

img = Image.open(SRC).convert("RGB")
a = np.asarray(img).astype(np.float32) / 255.0
lum = (0.2126 * a[..., 0] + 0.7152 * a[..., 1] + 0.0722 * a[..., 2])

for name, (shadow, highlight) in VARIANTS.items():
    t = np.clip((lum - 0.10) / 0.80, 0.0, 1.0)[..., None]
    out = (np.array(shadow) * (1.0 - t) + np.array(highlight) * t)
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8)).save(
        f"{OUT_DIR}\\{name}.png")
    print("saved", name)
