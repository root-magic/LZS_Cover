from PIL import Image

img = Image.open(r"C:\Users\Admin\photos_deepseek\repoz\.cache\label.png")
crop = img.crop((230, 0, 760, 66))
crop = crop.resize((crop.width * 2, crop.height * 2), Image.LANCZOS)
crop.save(r"C:\Users\Admin\photos_deepseek\repoz\.cache\label-crop.png")
print(crop.size)
