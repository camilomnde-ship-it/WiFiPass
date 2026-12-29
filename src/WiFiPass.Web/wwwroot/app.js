(() => {
  'use strict';

  const I18N = {
    en: {
      subtitle: 'Local Wi-Fi Control & Saved Profiles',
      demoMode: 'Demo Mode',
      loading: 'Loading...',
      connected: 'Connected',
      disconnected: 'Disconnected',
      radioOff: 'Radio Off',
      notConnected: 'Not connected',
      disableRadio: 'Turn Wi-Fi Off',
      enableRadio: 'Turn Wi-Fi On',
      disconnect: 'Disconnect',
      scanRefresh: 'Scan & Refresh',
      signal: 'Signal',
      bandChannel: 'Band / Channel',
      security: 'Security',
      linkRate: 'Link Rate (Rx / Tx)',
      bssid: 'BSSID',
      tabNetworks: 'Nearby Networks',
      tabProfiles: 'Saved Profiles',
      tabExport: 'Export',
      filterPlaceholder: 'Filter by SSID...',
      colNetwork: 'Network (SSID)',
      colSignal: 'Signal',
      colBand: 'Band / Ch',
      colSecurity: 'Security',
      colStatus: 'Status',
      colProfile: 'Profile (SSID)',
      colPassword: 'Password',
      colActions: 'Actions',
      badgeConnected: 'Connected',
      badgeSaved: 'Saved',
      badgeOpen: 'Open',
      connect: 'Connect',
      reveal: 'Reveal',
      hide: 'Hide',
      copy: 'Copy',
      detailsQr: 'Share / QR',
      forget: 'Forget',
      noNetworks: 'No networks found.',
      noProfiles: 'No saved profiles found.',
      exportTitle: 'Export Saved Wi-Fi Profiles',
      exportDesc: 'Download saved network profiles as structured JSON or CSV. Passwords are redacted by default for safety.',
      includePasswords: 'Include plaintext passwords in export',
      exportWarning: 'Warning: the downloaded file will contain plaintext Wi-Fi passwords. Store it securely and delete it when done.',
      downloadJson: 'Download JSON',
      downloadCsv: 'Download CSV',
      footerNote: 'Bound to localhost (127.0.0.1). Manage only networks on devices you own or administer.',
      connectTitle: 'Connect to Network',
      passwordLabel: 'Password (leave blank if saved or open)',
      showPassword: 'Show password',
      cancel: 'Cancel',
      detailsTitle: 'Profile Details & Share Payload',
      cipher: 'Cipher',
      connectionMode: 'Connection Mode',
      password: 'Password',
      qrPayloadLabel: 'Standard Wi-Fi QR URI (WIFI:...)',
      copyPayload: 'Copy URI',
      close: 'Close',
      forgetTitle: 'Forget Saved Profile?',
      forgetConfirmText: 'Remove saved credentials for:',
      copied: 'Copied to clipboard.',
      copyFailed: 'Clipboard unavailable.',
      openNoPass: '(Open network)',
      radioOffHint: 'Wi-Fi radio is turned off.',
    },
    es: {
      subtitle: 'Control Wi-Fi local y perfiles guardados',
      demoMode: 'Modo Demo',
      loading: 'Cargando...',
      connected: 'Conectado',
      disconnected: 'Desconectado',
      radioOff: 'Radio apagado',
      notConnected: 'Sin conexión',
      disableRadio: 'Apagar Wi-Fi',
      enableRadio: 'Encender Wi-Fi',
      disconnect: 'Desconectar',
      scanRefresh: 'Escanear y actualizar',
      signal: 'Señal',
      bandChannel: 'Banda / Canal',
      security: 'Seguridad',
      linkRate: 'Velocidad (Rx / Tx)',
      bssid: 'BSSID',
      tabNetworks: 'Redes cercanas',
      tabProfiles: 'Perfiles guardados',
      tabExport: 'Exportar',
      filterPlaceholder: 'Filtrar por SSID...',
      colNetwork: 'Red (SSID)',
      colSignal: 'Señal',
      colBand: 'Banda / Ch',
      colSecurity: 'Seguridad',
      colStatus: 'Estado',
      colProfile: 'Perfil (SSID)',
      colPassword: 'Contraseña',
      colActions: 'Acciones',
      badgeConnected: 'Conectada',
      badgeSaved: 'Guardada',
      badgeOpen: 'Abierta',
      connect: 'Conectar',
      reveal: 'Mostrar',
      hide: 'Ocultar',
      copy: 'Copiar',
      detailsQr: 'Compartir / QR',
      forget: 'Olvidar',
      noNetworks: 'No se encontraron redes.',
      noProfiles: 'No hay perfiles guardados.',
      exportTitle: 'Exportar perfiles Wi-Fi guardados',
      exportDesc: 'Descarga tus perfiles guardados en formato JSON o CSV. Por seguridad, las contraseñas se ocultan de forma predeterminada.',
      includePasswords: 'Incluir contraseñas en texto plano en la exportación',
      exportWarning: 'Advertencia: el archivo descargado contendrá contraseñas Wi-Fi en texto plano. Guárdalo en un lugar seguro.',
      downloadJson: 'Descargar JSON',
      downloadCsv: 'Descargar CSV',
      footerNote: 'Vinculado a localhost (127.0.0.1). Administra únicamente redes en dispositivos propios.',
      connectTitle: 'Conectar a la red',
      passwordLabel: 'Contraseña (déjala vacía si está guardada o es abierta)',
      showPassword: 'Mostrar contraseña',
      cancel: 'Cancelar',
      detailsTitle: 'Detalles del perfil y URI QR',
      cipher: 'Cifrado',
      connectionMode: 'Modo de conexión',
      password: 'Contraseña',
      qrPayloadLabel: 'URI QR estándar de Wi-Fi (WIFI:...)',
      copyPayload: 'Copiar URI',
      close: 'Cerrar',
      forgetTitle: '¿Olvidar perfil guardado?',
      forgetConfirmText: 'Eliminar las credenciales guardadas de:',
      copied: 'Copiado al portapapeles.',
      copyFailed: 'Portapapeles no disponible.',
      openNoPass: '(Red abierta)',
      radioOffHint: 'El radio Wi-Fi está apagado.',
    },
  };

  const state = {
    lang: (navigator.language || 'en').toLowerCase().startsWith('es') ? 'es' : 'en',
    activeTab: 'networks',
    filter: '',
    status: null,
    networks: [],
    profiles: [],
    revealedPasswords: new Map(),
    pendingConnectSsid: null,
    pendingForgetSsid: null,
  };

  const el = (id) => document.getElementById(id);
  const t = (key) => I18N[state.lang][key] || I18N.en[key] || key;

  function applyTranslations() {
    document.documentElement.lang = state.lang;
    document.querySelectorAll('[data-i18n]').forEach((node) => {
      node.textContent = t(node.dataset.i18n);
    });
    document.querySelectorAll('[data-i18n-placeholder]').forEach((node) => {
      node.placeholder = t(node.dataset.i18nPlaceholder);
    });
    el('langEn').classList.toggle('active', state.lang === 'en');
    el('langEs').classList.toggle('active', state.lang === 'es');
    renderStatus();
    renderNetworks();
    renderProfiles();
  }

  let toastTimer = null;
  function showToast(message, isError = false) {
    const node = el('toast');
    node.textContent = message;
    node.classList.remove('hidden', 'error', 'ok');
    node.classList.add(isError ? 'error' : 'ok');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => node.classList.add('hidden'), isError ? 5000 : 3200);
  }

  async function apiJson(url, options = {}) {
    const res = await fetch(url, {
      headers: { 'Content-Type': 'application/json', ...(options.headers || {}) },
      ...options,
    });
    const data = await res.json().catch(() => null);
    if (!res.ok) {
      throw new Error((data && data.message) || `Request failed (${res.status})`);
    }
    return data;
  }

  async function refreshAll() {
    try {
      const [status, networks, profiles] = await Promise.all([
        apiJson('/api/status'),
        apiJson('/api/networks'),
        apiJson('/api/profiles'),
      ]);
      state.status = status;
      state.networks = networks || [];
      state.profiles = profiles || [];
      renderStatus();
      renderNetworks();
      renderProfiles();
    } catch (err) {
      showToast(err.message, true);
    }
  }

  function renderStatus() {
    const s = state.status;
    if (!s) return;

    el('backendBadge').textContent = s.backend;
    el('demoBadge').classList.toggle('hidden', !s.isDemo);

    const indicator = el('statusIndicator');
    indicator.classList.remove('connected', 'radio-off');

    if (!s.radioEnabled) {
      indicator.classList.add('radio-off');
      el('statusStateText').textContent = t('radioOff');
      el('activeSsid').textContent = t('radioOff');
      el('radioToggleLabel').textContent = t('enableRadio');
      el('radioToggleBtn').setAttribute('aria-pressed', 'false');
    } else if (s.connected) {
      indicator.classList.add('connected');
      el('statusStateText').textContent = t('connected');
      el('activeSsid').textContent = s.ssid || '—';
      el('radioToggleLabel').textContent = t('disableRadio');
      el('radioToggleBtn').setAttribute('aria-pressed', 'true');
    } else {
      el('statusStateText').textContent = t('disconnected');
      el('activeSsid').textContent = t('notConnected');
      el('radioToggleLabel').textContent = t('disableRadio');
      el('radioToggleBtn').setAttribute('aria-pressed', 'true');
    }

    el('adapterMeta').textContent = `${s.interfaceName} — ${s.description}`;
    el('disconnectBtn').disabled = !s.connected;

    el('metricSignal').textContent = s.signalPercent != null ? `${s.signalPercent}%` : '—';
    el('metricBandChannel').textContent =
      s.band || s.channel ? `${s.band || '—'} / CH ${s.channel ?? '—'}` : '—';
    el('metricSecurity').textContent = s.authentication || '—';
    el('metricRate').textContent =
      s.receiveRateMbps != null || s.transmitRateMbps != null
        ? `${s.receiveRateMbps ?? '—'} / ${s.transmitRateMbps ?? '—'} Mbps`
        : '—';
    el('metricBssid').textContent = s.bssid || '—';
  }

  function createSignalElement(percent) {
    const wrap = document.createElement('span');
    wrap.className = 'signal-cell';
    const bars = document.createElement('span');
    bars.className = 'signal-bars';

    const activeBars = percent >= 75 ? 4 : percent >= 50 ? 3 : percent >= 25 ? 2 : 1;
    const toneClass = percent >= 60 ? 'on' : percent >= 35 ? 'mid' : 'low';
    for (let i = 1; i <= 4; i++) {
      const bar = document.createElement('span');
      if (i <= activeBars) bar.className = toneClass;
      bars.appendChild(bar);
    }

    const label = document.createElement('span');
    label.textContent = `${percent}%`;
    wrap.append(bars, label);
    return wrap;
  }

  function makeBadge(text, className) {
    const b = document.createElement('span');
    b.className = `badge ${className}`;
    b.textContent = text;
    return b;
  }

  function makeBtn(label, className, onClick) {
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = `btn btn-sm ${className}`;
    btn.textContent = label;
    btn.addEventListener('click', onClick);
    return btn;
  }

  function renderNetworks() {
    const tbody = el('networksTbody');
    tbody.replaceChildren();
    el('networksCount').textContent = String(state.networks.length);

    const query = state.filter.trim().toLowerCase();
    const filtered = state.networks.filter((n) => !query || n.ssid.toLowerCase().includes(query));

    el('networksEmpty').textContent =
      state.status && !state.status.radioEnabled ? t('radioOffHint') : t('noNetworks');
    el('networksEmpty').classList.toggle('hidden', filtered.length > 0);

    for (const net of filtered) {
      const tr = document.createElement('tr');

      const tdSsid = document.createElement('td');
      tdSsid.className = 'ssid-cell';
      tdSsid.textContent = net.ssid;

      const tdSig = document.createElement('td');
      tdSig.appendChild(createSignalElement(net.signalPercent));

      const tdBand = document.createElement('td');
      tdBand.className = 'mono';
      tdBand.textContent = `${net.band || '—'} · ${net.channel ?? '—'}`;

      const tdSec = document.createElement('td');
      tdSec.textContent = net.security;

      const tdStatus = document.createElement('td');
      const badges = document.createElement('div');
      badges.style.display = 'flex';
      badges.style.gap = '6px';
      badges.style.flexWrap = 'wrap';
      if (net.isConnected) badges.appendChild(makeBadge(t('badgeConnected'), 'badge-green'));
      if (net.isSaved) badges.appendChild(makeBadge(t('badgeSaved'), 'badge-blue'));
      if (net.security.toLowerCase() === 'open') badges.appendChild(makeBadge(t('badgeOpen'), 'badge-amber'));
      tdStatus.appendChild(badges);

      const tdActions = document.createElement('td');
      tdActions.className = 'align-right';
      const actions = document.createElement('div');
      actions.className = 'row-actions';

      if (net.isConnected) {
        actions.appendChild(makeBtn(t('disconnect'), 'btn-ghost', handleDisconnect));
      } else {
        actions.appendChild(
          makeBtn(t('connect'), 'btn-primary', () => {
            if (net.isSaved || net.security.toLowerCase() === 'open') {
              connectDirectly(net.ssid);
            } else {
              openConnectModal(net.ssid);
            }
          }),
        );
      }
      tdActions.appendChild(actions);

      tr.append(tdSsid, tdSig, tdBand, tdSec, tdStatus, tdActions);
      tbody.appendChild(tr);
    }
  }

  function renderProfiles() {
    const tbody = el('profilesTbody');
    tbody.replaceChildren();
    el('profilesCount').textContent = String(state.profiles.length);

    const query = state.filter.trim().toLowerCase();
    const filtered = state.profiles.filter((p) => !query || p.ssid.toLowerCase().includes(query));
    el('profilesEmpty').classList.toggle('hidden', filtered.length > 0);

    for (const profile of filtered) {
      const tr = document.createElement('tr');
      const revealed = state.revealedPasswords.get(profile.ssid);

      const tdSsid = document.createElement('td');
      tdSsid.className = 'ssid-cell';
      const wrap = document.createElement('div');
      wrap.style.display = 'flex';
      wrap.style.alignItems = 'center';
      wrap.style.gap = '8px';
      const nameSpan = document.createElement('span');
      nameSpan.textContent = profile.ssid;
      wrap.appendChild(nameSpan);
      if (profile.isActive) {
        wrap.appendChild(makeBadge(t('badgeConnected'), 'badge-green'));
      }
      tdSsid.appendChild(wrap);

      const tdSec = document.createElement('td');
      tdSec.textContent = profile.securityHint || '—';

      const tdPwd = document.createElement('td');
      const pwdSpan = document.createElement('span');
      pwdSpan.className = 'pwd-mask';
      if (revealed) {
        if (!revealed.hasPassword) {
          pwdSpan.textContent = t('openNoPass');
        } else {
          pwdSpan.textContent = revealed.password || '—';
          pwdSpan.classList.add('revealed');
        }
      } else {
        pwdSpan.textContent = '••••••••••••';
      }
      tdPwd.appendChild(pwdSpan);

      const tdActions = document.createElement('td');
      tdActions.className = 'align-right';
      const actions = document.createElement('div');
      actions.className = 'row-actions';

      actions.appendChild(
        makeBtn(revealed ? t('hide') : t('reveal'), 'btn-secondary', () => toggleReveal(profile.ssid)),
      );

      if (revealed && revealed.hasPassword && revealed.password) {
        actions.appendChild(makeBtn(t('copy'), 'btn-ghost', () => copyText(revealed.password)));
      }

      actions.appendChild(makeBtn(t('detailsQr'), 'btn-ghost', () => openDetailsModal(profile.ssid)));
      actions.appendChild(makeBtn(t('connect'), 'btn-ghost', () => connectDirectly(profile.ssid)));
      actions.appendChild(makeBtn(t('forget'), 'btn-danger', () => openForgetModal(profile.ssid)));

      tdActions.appendChild(actions);
      tr.append(tdSsid, tdSec, tdPwd, tdActions);
      tbody.appendChild(tr);
    }
  }

  async function toggleReveal(ssid) {
    if (state.revealedPasswords.has(ssid)) {
      state.revealedPasswords.delete(ssid);
      renderProfiles();
      return;
    }

    try {
      const details = await apiJson(`/api/profiles/details?ssid=${encodeURIComponent(ssid)}&reveal=true`);
      state.revealedPasswords.set(ssid, details);
      renderProfiles();
    } catch (err) {
      showToast(err.message, true);
    }
  }

  async function copyText(text) {
    try {
      await navigator.clipboard.writeText(text);
      showToast(t('copied'));
    } catch {
      showToast(t('copyFailed'), true);
    }
  }

  async function connectDirectly(ssid, password = null) {
    try {
      const res = await apiJson('/api/connect', {
        method: 'POST',
        body: JSON.stringify({ ssid, password }),
      });
      showToast(res.message);
      await refreshAll();
    } catch (err) {
      showToast(err.message, true);
    }
  }

  async function handleDisconnect() {
    try {
      const res = await apiJson('/api/disconnect', { method: 'POST' });
      showToast(res.message);
      await refreshAll();
    } catch (err) {
      showToast(err.message, true);
    }
  }

  async function handleRadioToggle() {
    if (!state.status) return;
    try {
      const res = await apiJson('/api/radio', {
        method: 'POST',
        body: JSON.stringify({ enabled: !state.status.radioEnabled }),
      });
      showToast(res.message);
      await refreshAll();
    } catch (err) {
      showToast(err.message, true);
    }
  }

  function openConnectModal(ssid) {
    state.pendingConnectSsid = ssid;
    el('connectModalSsid').textContent = ssid;
    el('connectPasswordInput').value = '';
    el('connectPasswordInput').type = 'password';
    el('toggleConnectPassword').checked = false;
    el('connectModal').classList.remove('hidden');
    el('connectPasswordInput').focus();
  }

  function closeConnectModal() {
    state.pendingConnectSsid = null;
    el('connectModal').classList.add('hidden');
  }

  async function openDetailsModal(ssid) {
    try {
      const details = await apiJson(`/api/profiles/details?ssid=${encodeURIComponent(ssid)}&reveal=true`);
      state.revealedPasswords.set(ssid, details);
      renderProfiles();

      el('detailsModalSsid').textContent = details.ssid;
      el('detailsSecurity').textContent = details.authentication;
      el('detailsCipher').textContent = details.cipher;
      el('detailsMode').textContent = details.connectionMode;
      el('detailsPassword').textContent = details.hasPassword ? (details.password || '—') : t('openNoPass');
      el('detailsQrPayload').value = details.qrPayload || '';
      el('detailsModal').classList.remove('hidden');
    } catch (err) {
      showToast(err.message, true);
    }
  }

  function closeDetailsModal() {
    el('detailsModal').classList.add('hidden');
  }

  function openForgetModal(ssid) {
    state.pendingForgetSsid = ssid;
    el('forgetModalSsid').textContent = ssid;
    el('forgetModal').classList.remove('hidden');
  }

  function closeForgetModal() {
    state.pendingForgetSsid = null;
    el('forgetModal').classList.add('hidden');
  }

  async function confirmForget() {
    if (!state.pendingForgetSsid) return;
    const ssid = state.pendingForgetSsid;
    closeForgetModal();
    try {
      const res = await apiJson(`/api/profiles?ssid=${encodeURIComponent(ssid)}`, {
        method: 'DELETE',
      });
      state.revealedPasswords.delete(ssid);
      showToast(res.message);
      await refreshAll();
    } catch (err) {
      showToast(err.message, true);
    }
  }

  function triggerExport(format) {
    const includePasswords = el('exportIncludePasswords').checked;
    const url = `/api/export?format=${encodeURIComponent(format)}&includePasswords=${includePasswords}`;
    window.location.assign(url);
  }

  function switchTab(tab) {
    state.activeTab = tab;
    document.querySelectorAll('.tab-btn').forEach((btn) => {
      const active = btn.dataset.tab === tab;
      btn.classList.toggle('active', active);
      btn.setAttribute('aria-selected', String(active));
    });
    el('panelNetworks').classList.toggle('hidden', tab !== 'networks');
    el('panelProfiles').classList.toggle('hidden', tab !== 'profiles');
    el('panelExport').classList.toggle('hidden', tab !== 'export');
    el('searchWrap').classList.toggle('hidden', tab === 'export');
  }

  // Event bindings
  el('langEn').addEventListener('click', () => { state.lang = 'en'; applyTranslations(); });
  el('langEs').addEventListener('click', () => { state.lang = 'es'; applyTranslations(); });
  el('radioToggleBtn').addEventListener('click', handleRadioToggle);
  el('disconnectBtn').addEventListener('click', handleDisconnect);
  el('refreshBtn').addEventListener('click', refreshAll);

  document.querySelectorAll('.tab-btn').forEach((btn) => {
    btn.addEventListener('click', () => switchTab(btn.dataset.tab));
  });

  el('searchInput').addEventListener('input', (e) => {
    state.filter = e.target.value;
    renderNetworks();
    renderProfiles();
  });

  el('toggleConnectPassword').addEventListener('change', (e) => {
    el('connectPasswordInput').type = e.target.checked ? 'text' : 'password';
  });

  el('connectCancelBtn').addEventListener('click', closeConnectModal);
  el('connectForm').addEventListener('submit', async (e) => {
    e.preventDefault();
    if (!state.pendingConnectSsid) return;
    const ssid = state.pendingConnectSsid;
    const password = el('connectPasswordInput').value || null;
    closeConnectModal();
    await connectDirectly(ssid, password);
  });

  el('detailsCloseBtn').addEventListener('click', closeDetailsModal);
  el('copyQrPayloadBtn').addEventListener('click', () => copyText(el('detailsQrPayload').value));

  el('forgetCancelBtn').addEventListener('click', closeForgetModal);
  el('forgetConfirmBtn').addEventListener('click', confirmForget);

  el('exportIncludePasswords').addEventListener('change', (e) => {
    el('exportWarning').classList.toggle('hidden', !e.target.checked);
  });
  el('exportJsonBtn').addEventListener('click', () => triggerExport('json'));
  el('exportCsvBtn').addEventListener('click', () => triggerExport('csv'));

  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape') {
      closeConnectModal();
      closeDetailsModal();
      closeForgetModal();
    }
  });

  applyTranslations();
  refreshAll();
})();
