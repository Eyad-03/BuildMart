/*!
 * FoxNetSoft Torque theme script (vanilla JS, no dependencies).
 * Sticky header state, mobile drawer, mega menu hover intent, header counters, back-to-top,
 * the mobile add-to-cart bar, copy buttons for part numbers, the Garage button (last vehicle searched
 * with nopCommerce's Year / Make / Model search, kept in this browser) and the size finders of the
 * companion plugin. Options are classes on <html>; nothing here requires the plugin.
 */
(function () {
  'use strict';
  var doc = document, root = doc.documentElement;
  root.classList.add('torque-js');

  var desktop = window.matchMedia('(min-width: 1024px)');
  var reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
  function $(sel, ctx) { return (ctx || doc).querySelector(sel); }
  function $$(sel, ctx) { return Array.prototype.slice.call((ctx || doc).querySelectorAll(sel)); }
  function onMq(mq, fn) { if (mq.addEventListener) mq.addEventListener('change', fn); else if (mq.addListener) mq.addListener(fn); }

  /* ---------- sticky header shadow ---------- */
  function initSticky() {
    var wrap = $('.torque-header-wrap');
    if (!wrap || !('IntersectionObserver' in window)) return;
    var sentinel = doc.createElement('div');
    sentinel.setAttribute('aria-hidden', 'true');
    sentinel.style.cssText = 'position:absolute;top:0;left:0;width:1px;height:1px;pointer-events:none';
    doc.body.insertBefore(sentinel, doc.body.firstChild);
    new IntersectionObserver(function (entries) {
      var stuck = !entries[0].isIntersecting && root.classList.contains('torque-sticky-header');
      wrap.classList.toggle('is-stuck', stuck);
    }, { rootMargin: '120px 0px 0px 0px' }).observe(sentinel);
  }

  /* ---------- mobile drawer ---------- */
  function initDrawer() {
    var drawer = $('#torque-drawer'), button = $('.torque-menu-button');
    if (!drawer || !button) return;
    var backdrop = $('.torque-drawer-backdrop'), closeBtn = $('.torque-drawer__close', drawer);
    var extra = $('.torque-drawer__extra', drawer);
    var selectors = $('.torque-topbar .header-selectors-wrapper');
    var selectorsHome = selectors ? selectors.parentNode : null;
    var lastFocus = null;

    // account and wishlist links for the drawer (copies without ids)
    if (extra && !extra.firstChild) {
      var list = doc.createElement('div');
      list.className = 'torque-drawer__links';
      $$('.header-links a.ico-account, .header-links a.ico-login, .header-links a.ico-register, .header-links a.ico-inbox, .header-links a.ico-wishlist, .header-links a.ico-logout').forEach(function (a) {
        var c = doc.createElement('a');
        c.href = a.getAttribute('href');
        c.className = a.className.replace(/\btorque-hl__btn\b/, '').trim();
        var icon = a.querySelector('.torque-icon');
        if (icon) c.appendChild(icon.cloneNode(false));
        var label = a.querySelector('.torque-hl__label, .wishlist-label, .inbox-label');
        c.appendChild(doc.createTextNode(' ' + (label ? label.textContent : a.textContent).trim()));
        list.appendChild(c);
      });
      if (list.firstChild) extra.appendChild(list);
    }

    function placeSelectors() {
      if (!selectors || !extra) return;
      if (desktop.matches) { if (selectors.parentNode !== selectorsHome) selectorsHome.appendChild(selectors); }
      else if (selectors.parentNode !== extra) extra.appendChild(selectors);
    }
    placeSelectors();

    function focusables() {
      return $$('a[href], button:not([disabled]), select, input, [tabindex]:not([tabindex="-1"])', drawer)
        .filter(function (el) { return el.offsetParent !== null; });
    }
    function open() {
      lastFocus = doc.activeElement;
      drawer.classList.add('is-open');
      if (backdrop) { backdrop.hidden = false; requestAnimationFrame(function () { backdrop.classList.add('is-open'); }); }
      root.classList.add('torque-drawer-open');
      button.setAttribute('aria-expanded', 'true');
      drawer.setAttribute('aria-modal', 'true');
      drawer.setAttribute('role', 'dialog');
      setTimeout(function () { (closeBtn || focusables()[0] || drawer).focus(); }, 30);
    }
    function close(restore) {
      if (!drawer.classList.contains('is-open')) return;
      drawer.classList.remove('is-open');
      drawer.removeAttribute('aria-modal');
      drawer.removeAttribute('role');
      if (backdrop) { backdrop.classList.remove('is-open'); setTimeout(function () { backdrop.hidden = true; }, reduceMotion.matches ? 0 : 280); }
      root.classList.remove('torque-drawer-open');
      button.setAttribute('aria-expanded', 'false');
      if (restore !== false && lastFocus && lastFocus.focus) lastFocus.focus();
    }
    button.addEventListener('click', function () { drawer.classList.contains('is-open') ? close() : open(); });
    if (closeBtn) closeBtn.addEventListener('click', function () { close(); });
    if (backdrop) backdrop.addEventListener('click', function () { close(); });
    drawer.addEventListener('keydown', function (e) {
      if (!drawer.classList.contains('is-open')) return;
      if (e.key === 'Escape') { e.preventDefault(); close(); return; }
      if (e.key !== 'Tab') return;
      var f = focusables(); if (!f.length) return;
      var first = f[0], last = f[f.length - 1];
      if (e.shiftKey && doc.activeElement === first) { e.preventDefault(); last.focus(); }
      else if (!e.shiftKey && doc.activeElement === last) { e.preventDefault(); first.focus(); }
    });
    onMq(desktop, function () { close(false); placeSelectors(); });
  }

  /* ---------- mega menu: hover intent, touch, keyboard ---------- */
  function initMenu() {
    var items = $$('.torque-drawer .menu > .menu__item.menu-dropdown');
    if (!items.length) return;
    var openItem = null;
    function setOpen(item) {
      if (openItem && openItem !== item) openItem.classList.remove('is-open');
      openItem = item;
      if (item) item.classList.add('is-open');
      items.forEach(function (it) {
        var a = it.querySelector('.menu__item-toggle > .menu__link');
        if (a) a.setAttribute('aria-expanded', it === item ? 'true' : 'false');
      });
    }
    items.forEach(function (item) {
      var timer;
      item.addEventListener('mouseenter', function () {
        if (!desktop.matches) return;
        clearTimeout(timer);
        timer = setTimeout(function () { setOpen(item); }, openItem ? 0 : 110);
      });
      item.addEventListener('mouseleave', function () {
        if (!desktop.matches) return;
        clearTimeout(timer);
        timer = setTimeout(function () { if (openItem === item) setOpen(null); }, 180);
      });
      var link = item.querySelector('.menu__item-toggle > .menu__link');
      if (link) link.addEventListener('click', function (e) {
        // first tap on a touch screen opens the panel, the second follows the link
        if (desktop.matches && item.dataset.torqueTouch === '1' && openItem !== item) { e.preventDefault(); setOpen(item); }
      });
      item.addEventListener('pointerdown', function (e) { item.dataset.torqueTouch = e.pointerType === 'touch' ? '1' : '0'; });
    });
    doc.addEventListener('keydown', function (e) {
      if (e.key !== 'Escape' || !desktop.matches) return;
      var cur = openItem || (doc.activeElement && doc.activeElement.closest && doc.activeElement.closest('.menu > .menu__item'));
      if (!cur) return;
      setOpen(null);
      cur.classList.add('is-closing');
      var a = cur.querySelector('.menu__link'); if (a) a.focus();
      setTimeout(function () { cur.classList.remove('is-closing'); }, 50);
      cur.addEventListener('focusout', function rm() { cur.classList.remove('is-closing'); cur.removeEventListener('focusout', rm); });
    });
    doc.addEventListener('click', function (e) { if (openItem && !openItem.contains(e.target)) setOpen(null); });
  }

  /* ---------- header counters: "(3)" from nop's AJAX cart becomes "3" ---------- */
  function initCounters() {
    var box = $('.header-links');
    if (!box) return;
    function normalize() {
      $$('.cart-qty, .wishlist-qty, .inbox-unread', box).forEach(function (el) {
        var m = (el.textContent || '').match(/\d+/);
        var n = m ? m[0] : '0';
        if (el.textContent !== n) el.textContent = n;
        if (el.getAttribute('data-count') !== n) el.setAttribute('data-count', n);
        el.classList.add('torque-count');
      });
    }
    normalize();
    if ('MutationObserver' in window) new MutationObserver(function () { normalize(); }).observe(box, { childList: true, subtree: true, characterData: true });
  }

  /* ---------- back to top ---------- */
  function initToTop() {
    var btn = $('.torque-totop');
    if (!btn) return;
    var ticking = false;
    function update() { ticking = false; btn.classList.toggle('is-visible', window.scrollY > window.innerHeight * 1.5); }
    window.addEventListener('scroll', function () { if (!ticking) { ticking = true; requestAnimationFrame(update); } }, { passive: true });
    btn.hidden = false;
    btn.addEventListener('click', function () { window.scrollTo({ top: 0, behavior: reduceMotion.matches ? 'auto' : 'smooth' }); var s = $('.skip'); if (s) s.focus({ preventScroll: true }); });
    update();
  }

  /* ---------- product page: mobile add-to-cart bar ---------- */
  function initBuyBar() {
    var page = $('.product-details-page');
    if (!page || !('IntersectionObserver' in window)) return;
    var real = $('.overview .add-to-cart-button', page) || $('.add-to-cart-button', page);
    var panel = real && (real.closest('.add-to-cart') || real.parentNode);
    if (!real || !panel) return;
    var name = $('.product-name h1', page);
    var bar = doc.createElement('div');
    bar.className = 'torque-buybar';
    bar.setAttribute('aria-hidden', 'true');
    bar.innerHTML = '<div class="torque-buybar__info"><span class="torque-buybar__name"></span><span class="torque-buybar__price"></span></div><button type="button" class="button-1 torque-buybar__button" tabindex="-1"></button>';
    $('.torque-buybar__name', bar).textContent = name ? name.textContent.trim() : '';
    $('.torque-buybar__button', bar).textContent = (real.textContent || '').trim();
    $('.torque-buybar__button', bar).addEventListener('click', function () {
      if (real.disabled) { panel.scrollIntoView({ behavior: 'smooth', block: 'center' }); return; }
      real.click();
    });
    doc.body.appendChild(bar);
    function price() {
      var p = $('.overview .product-price [id^="price-value"], .overview .product-price span', page);
      $('.torque-buybar__price', bar).textContent = p ? p.textContent.trim() : '';
    }
    // a scroll check, not only an IntersectionObserver: when the page jumps past the panel (anchor link,
    // restored scroll position) the panel goes from below the fold to above it without ever intersecting
    var shown = false, ticking = false;
    function update() {
      ticking = false;
      var show = !desktop.matches && panel.getBoundingClientRect().bottom < 0;
      if (show === shown) return;
      shown = show;
      if (show) price();
      bar.classList.toggle('is-visible', show);
      root.classList.toggle('torque-has-buybar', show);
    }
    function request() { if (!ticking) { ticking = true; requestAnimationFrame(update); } }
    window.addEventListener('scroll', request, { passive: true });
    window.addEventListener('resize', request);
    new IntersectionObserver(request).observe(panel);
    update();
  }

  /* ---------- part numbers: copy buttons (SKU, MPN, GTIN on the product page) ---------- */
  function initCopy() {
    var values = $$('[data-torque-copy]');
    if (!values.length || !navigator.clipboard) return;
    values.forEach(function (value) {
      var row = value.parentNode;
      if (!row || row.querySelector('.torque-copy')) return;
      var plate = value.closest('[data-torque-copy-label]');
      var label = row.querySelector('.label');
      var btn = doc.createElement('button');
      btn.type = 'button';
      btn.className = 'torque-copy';
      btn.setAttribute('aria-label', ((plate && plate.getAttribute('data-torque-copy-label')) || 'Copy') + (label ? ' ' + label.textContent.trim() : ''));
      // a sibling, not a child: nop's attribute change script replaces the text of the value span
      value.insertAdjacentElement('afterend', btn);
      btn.addEventListener('click', function () {
        navigator.clipboard.writeText((value.textContent || '').trim()).then(function () {
          btn.classList.add('is-copied');
          setTimeout(function () { btn.classList.remove('is-copied'); }, 1600);
        });
      });
    });
  }

  /* ---------- garage: the last vehicle searched with the Year / Make / Model search ---------- */
  var GARAGE_KEY = 'torque.garage';
  function readGarage() {
    try { return JSON.parse(localStorage.getItem(GARAGE_KEY) || 'null'); } catch (e) { return null; }
  }
  function initGarage() {
    // remember the vehicle on the results page of the native search (/search-ymm/?fl1id=..&fl2id=..&fl3id=..)
    if (/\/search-ymm\/?$/i.test(location.pathname) && 'URLSearchParams' in window) {
      var q = new URLSearchParams(location.search), v = {};
      ['fl1id', 'fl2id', 'fl3id'].forEach(function (k) { var x = q.get(k); if (x) v[k] = x; });
      if (v.fl1id) { try { localStorage.setItem(GARAGE_KEY, JSON.stringify(v)); } catch (e) { } }
    }
    var link = $('[data-torque-garage]');
    var saved = readGarage();
    if (!link || !saved || !saved.fl1id) return;
    var parts = [saved.fl1id, saved.fl2id, saved.fl3id].filter(Boolean);
    var base = link.getAttribute('href').split('?')[0];
    link.setAttribute('href', base + '?' + parts.map(function (p, i) { return 'fl' + (i + 1) + 'id=' + encodeURIComponent(p); }).join('&'));
    var label = $('.torque-garage__vehicle', link);
    if (label) label.textContent = parts.join(' ');
    link.setAttribute('title', parts.join(' '));
    link.classList.add('has-vehicle');
  }

  /* ---------- size finders (companion plugin): open the category with nop's spec filter ?specs=1,5,9 ---------- */
  function initSizeFinders() {
    $$('form[data-torque-specs]').forEach(function (form) {
      form.addEventListener('submit', function () {
        var ids = $$('select[data-torque-spec]', form).map(function (s) { return s.value; }).filter(Boolean);
        var hidden = $('input[name="specs"]', form);
        if (!hidden) return;
        hidden.value = ids.join(',');
        hidden.disabled = !ids.length;
      });
      form.addEventListener('reset', function () {
        setTimeout(function () { var h = $('input[name="specs"]', form); if (h) { h.value = ''; h.disabled = false; } }, 0);
      });
    });
  }

  function init() {
    [initSticky, initDrawer, initMenu, initCounters, initToTop, initBuyBar, initCopy, initGarage, initSizeFinders].forEach(function (fn) {
      try { fn(); } catch (err) { if (window.console) console.warn('Torque:', err); }
    });
  }
  if (doc.readyState === 'loading') doc.addEventListener('DOMContentLoaded', init); else init();
})();
