from PIL import Image

img = Image.open(r"C:\Users\Admin\photos_deepseek\repoz\.cache\icondark.png")
crop = img.crop((300, 200, 720, 500))
crop = crop.resize((crop.width * 2, crop.height * 2), Image.LANCZOS)
crop.save(r"C:\Users\Admin\photos_deepseek\repoz\.cache\icondark-crop.png")
print(crop.size)
