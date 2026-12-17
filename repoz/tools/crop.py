from PIL import Image

src = r"C:\Users\Admin\photos_deepseek\repoz\.cache\sch2-0.png"
img = Image.open(src)
crop = img.crop((270, 215, 740, 545))
crop = crop.resize((crop.width * 2, crop.height * 2), Image.LANCZOS)
crop.save(r"C:\Users\Admin\photos_deepseek\repoz\.cache\sch2-0-crop.png")
print(crop.size)
