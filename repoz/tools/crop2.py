from PIL import Image

src = r"C:\Users\Admin\photos_deepseek\repoz\.cache\tb.png"
img = Image.open(src)
crop = img.crop((20, 60, 480, 120))
crop = crop.resize((crop.width * 2, crop.height * 2), Image.LANCZOS)
crop.save(r"C:\Users\Admin\photos_deepseek\repoz\.cache\tb-crop.png")
print(crop.size)
