from PIL import Image

img = Image.open(r"C:\Users\Admin\photos_deepseek\repoz\.cache\find.png").convert("RGB")

def sample(x, y):
    return img.getpixel((x, y))

# Print a few pixels across the title and matrix heading
for label, box in [
    ("title", (80, 18, 260, 34)),
    ("matrix", (50, 150, 120, 165)),
]:
    x0, y0, x1, y1 = box
    best = (0, 0, 0)
    best_sum = -1
    for y in range(y0, y1):
        for x in range(x0, x1):
            p = img.getpixel((x, y))
            s = sum(p)
            if s > best_sum:
                best_sum = s
                best = p
    print(label, "brightest", best)
