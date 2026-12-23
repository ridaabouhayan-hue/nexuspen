TD = ROOT + '/try/'
def tu(n): return 'data:image/webp;base64,' + base64.b64encode(open(TD + n + '.webp', 'rb').read()).decode()
def try_section():
    ic = lambda n: icon(n, '', '1.75').replace('class="" ', '')
    b = lambda attr, name, inner, cls='': f'<button type="button" {attr} class="{cls}" aria-label="{name}" title="{name}">{inner}</button>'
    t = lambda key, name, ico, cls='desk': b(f'data-t="{key}" aria-pressed="false"', name, ic(ico), cls)
    hr = '<hr class="desk">'
    stip = '<i class="stip"></i>'
    lg = f'<span>{LOGO}</span>'
    barh = (b('data-a="logo"', 'Hide everything', lg, 'logo') + t('muis', 'Mouse', 'muis', '') + hr + t('pen', 'Pen', 'pen', '') + t('markeer', 'Highlighter', 'markeer', '') + t('laser', 'Laser pointer', 'laser') + hr
            + t('vormen', 'Shapes', 'vormen', '') + t('tekst', 'Text', 'tekst') + t('gum', 'Eraser', 'gum') + hr + b('data-a="kleur" aria-expanded="false"', 'Colour and thickness', stip) + t('stempel', 'Stamp', 'stempel') + t('focus', 'Spotlight', 'focus') + t('loep', 'Magnifier', 'zoom') + t('pixel', 'Pixelate', 'pixel') + hr
            + b('data-a="undo"', 'Undo', ic('undo')) + b('data-a="wis"', 'Clear everything', ic('prullenbak'), 'desk') + hr + t('bord', 'Board', 'bord') + t('timer', 'Timer', 'timer')
            + b('data-a="meer" aria-expanded="false"', 'More tools', ic('puntjes'), 'mob'))
    names = ['Black', 'Blue', 'Red', 'Green', 'Yellow', 'Orange', 'Purple', 'Pink', 'Brown', 'Grey', 'White', 'Light blue', 'Teal', 'Dark green', 'Navy', 'Burgundy']
    cols = ['#111111', '#2962FF', '#FF1F3D', '#00C853', '#FFD400', '#FF7A00', '#AA00FF', '#FF2D95', '#8D5524', '#8E8E93', '#FFFFFF', '#00B8FF', '#00BFA5', '#1B5E20', '#0D2C6C', '#8E1B3A']
    kl = ''.join(b(f'data-k="{i}"', n, f'<i style="background:{c}"></i>') for i, (n, c) in enumerate(zip(names, cols)))
    dk = ''.join(b(f'data-d="{i}"', n, f'<i style="width:{s}px;height:{s}px"></i>') for i, (n, s) in enumerate([('Thin', 5), ('Medium', 9), ('Thick', 14), ('Extra thick', 20)]))
    vm = ''.join(b(f'data-s="{k}"', n, ic(k)) for k, n in [('lijn', 'Line'), ('pijl', 'Arrow'), ('rechthoek', 'Rectangle'), ('cirkel', 'Circle')])
    st = ''.join(b(f'data-z="{k}"', n, h) for k, n, h in [('nummer', 'Number', '<span style="width:24px;height:24px;border-radius:50%;background:#fff;color:#111;display:grid;place-items:center">1</span>'), ('vink', 'Check mark', f'<span style="color:#00C853">{ic("vink")}</span>'), ('kruis', 'Cross', f'<span style="color:#FF1F3D">{ic("kruis")}</span>'), ('ster', 'Star', f'<span style="color:#FFD400">{ic("ster")}</span>')])
    bd = ('<div class="rij">' + ''.join(b(f'data-b="{i}"', n, n, 'tekst') for i, n in [(1, 'White'), (2, 'Green'), (0, 'Close')]) + '</div><div class="rij">'
          + ''.join(b(f'data-l="{i}"', n, n, 'tekst') for i, n in [(0, 'Plain'), (1, 'Lines'), (2, 'Squares')]) + '</div>')
    mr = ''.join(t(k, n, i, '') for k, n, i in [('tekst', 'Text', 'tekst'), ('gum', 'Eraser', 'gum'), ('laser', 'Laser pointer', 'laser'), ('stempel', 'Stamp', 'stempel'), ('focus', 'Spotlight', 'focus'), ('loep', 'Magnifier', 'zoom'), ('pixel', 'Pixelate', 'pixel'), ('bord', 'Board', 'bord'), ('timer', 'Timer', 'timer')]) + b('data-a="wis"', 'Clear everything', ic('prullenbak'))
    kk = ('<div class="rij"><b role="timer">05:00</b>' + b('data-c="start"', 'Start', ic('afspelen') + ic('pauze'), 'start') + b('data-c="reset"', 'Start again', ic('terugzetten')) + b('data-c="dicht"', 'Close timer', ic('kruis')) + '</div><div class="rij tijd">'
          + ''.join(b(f'data-c="{c}"', n, x) for c, n, x in [('-1', 'One minute less', '-1'), ('+1', 'One minute more', '+1'), ('1', '1 minute', '1'), ('5', '5 minutes', '5'), ('10', '10 minutes', '10')]) + '</div>')
    return f"""<section id="try" class="scroll-mt-20 py-16 md:py-section">
    <div class="mx-auto flex max-w-[1168px] flex-col gap-8 px-6">
      <div class="flex flex-col items-center gap-3 text-center">
        <h2 class="{H2}">Try it <span class="text-primary">right here</span></h2>
        <p class="max-w-2xl font-body text-body-lg text-dark-on-surface-variant text-pretty">A small copy of NexusPen that runs on this page. Pick a tool and use it on the slide.</p>
      </div>
      <div class="flex flex-col gap-4">
        <div class="try rust" data-d="{tu('d')}" data-m="{tu('m')}">
          <canvas role="img" aria-label="A slide with website visitors to draw on"></canvas>
          <input class="typ" type="text" maxlength="40" autocomplete="off" autocapitalize="off" spellcheck="false" aria-label="Text on the slide">
          <div class="klok">{kk}</div>
          <div class="bar" role="toolbar" aria-label="NexusPen toolbar">{barh}</div>
          <div class="pop vm rij">{vm}</div><div class="pop st rij">{st}</div>
          <div class="pop kl"><div class="kleuren">{kl}</div><div class="rij dik">{dk}</div></div>
          <div class="pop bd">{bd}</div><div class="pop meer">{mr}</div>
        </div>
        <p class="trytip font-body text-body-md text-dark-on-surface" aria-live="polite"></p>
        <p class="text-center font-body text-body-sm text-dark-on-surface-variant text-pretty">Recording, screenshots, saving and settings are only in the app. What you draw here is not saved or sent anywhere.</p>
      </div>
    </div>
  </section>
  <script>{open(TD + 'try.js').read()}</script>"""
TRY_CSS = open(TD + 'try.css').read()
