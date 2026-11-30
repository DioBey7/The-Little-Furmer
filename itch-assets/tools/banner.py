from compose import *
W,H=1920,600
bg=Image.open(L+'bg_farm_wide.png').convert('RGB')
s=W*1.15/bg.width
bg=bg.resize((int(bg.width*s),int(bg.height*s)),Image.LANCZOS)
l=(bg.width-W)//2; t=int(bg.height*0.12)
bg=bg.crop((l,t,l+W,t+H)).filter(ImageFilter.GaussianBlur(5))
bg=ImageEnhance.Color(bg).enhance(1.15)
bg=sun_glow(bg,W*0.5,0,W*0.6,amt=0.5)
c=bg.convert('RGBA')
hero=ImageEnhance.Brightness(fit_h(lay('hero_b_run_stack5.png'),H*0.90)).enhance(1.08)
place(c,hero,W*0.16,H*1.02,glow=0.55)
m1=fit_h(lay('mouse_cust_2.png'),H*0.62); m2=ImageOps.mirror(fit_h(lay('mouse_helper.png'),H*0.66))
place(c,m1,W*0.80,H*1.0,blur=0.5); place(c,m2,W*0.91,H*1.03,blur=0.5)
cash=fit_h(lay('props_cash.png'),H*0.30).rotate(-12,expand=True,resample=Image.BICUBIC)

img=vignette(grade(c),0.35).convert('RGBA')
logo=Image.open(D+'logo.png'); lh=int(H*0.80)
logo=logo.resize((int(logo.width*lh/logo.height),lh),Image.LANCZOS)
img.alpha_composite(logo,((W-logo.width)//2,int(H*0.08)))
img=img.convert('RGB').resize((960,300),Image.LANCZOS); img.save(D+'banner_960x300.png')
