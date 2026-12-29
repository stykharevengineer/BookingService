const $ = (selector, root = document) => root.querySelector(selector);

const state = { session: loadSession(), date: isoDate(new Date()), bookings: [], creating: false, loadId: 0 };

// ---------- API

class ApiError extends Error {
  constructor(message, status) { super(message); this.status = status; }
}

async function api(path, { method = 'GET', body } = {}) {
  const headers = {};
  if (body) headers['Content-Type'] = 'application/json';
  if (state.session) headers.Authorization = `Bearer ${state.session.accessToken}`;

  const response = await fetch(`/api${path}`, { method, headers, body: body && JSON.stringify(body) });
  const data = await response.json().catch(() => null);
  if (response.ok) return data;

  if (response.status === 401 && state.session) setSession(null);
  const fieldErrors = data?.errors && Object.values(data.errors).flat().join(' ');
  throw new ApiError(fieldErrors || data?.detail || data?.title || 'Something went wrong. Try again.', response.status);
}

// ---------- Session (kept for this tab only)

function loadSession() {
  try {
    const session = JSON.parse(sessionStorage.getItem('session'));
    return session && new Date(session.expiresAt) > new Date() ? session : null;
  } catch { return null; }
}

function setSession(session) {
  state.session = session;
  if (session) sessionStorage.setItem('session', JSON.stringify(session));
  else sessionStorage.removeItem('session');
  renderAccount();
}

// ---------- Rendering

function element(tag, props = {}, ...children) {
  const node = Object.assign(document.createElement(tag), props);
  node.append(...children); // strings become text nodes, never HTML
  return node;
}

function renderAccount() {
  $('#account').replaceChildren(...(state.session
    ? [element('span', { textContent: state.session.displayName }),
       element('button', { type: 'button', textContent: 'Sign out', onclick: () => { setSession(null); refresh(); } })]
    : [element('button', { type: 'button', textContent: 'Sign in', onclick: openSignIn })]));
}

const minutes = time => { const [hours, mins] = time.split(':').map(Number); return hours * 60 + mins; };

function renderBoard(rows) {
  const board = $('#board');
  if (rows.length === 0) {
    board.replaceChildren(element('p', { className: 'name', textContent: 'No resources yet.' }));
    return;
  }

  const from = Math.floor(Math.min(...rows.map(r => minutes(r.resource.opensAt))) / 60) * 60;
  const to = Math.ceil(Math.max(...rows.map(r => minutes(r.resource.closesAt))) / 60) * 60;
  const position = (start, length) =>
    `left:calc(${(start - from) / (to - from) * 100}% + 2px);width:calc(${length / (to - from) * 100}% - 4px)`;

  const hours = element('div', { className: 'track hours' });
  for (let time = from; time < to; time += 60) {
    const hour = element('span', { textContent: `${String(time / 60).padStart(2, '0')}:00` });
    hour.style.cssText = position(time, 60);
    hours.append(hour);
  }

  board.replaceChildren(
    element('div', { className: 'row' }, element('div', { className: 'name' }), hours),
    ...rows.map(({ resource, slots }) => {
      const track = element('div', { className: 'track' });
      for (const slot of slots) {
        const node = renderSlot(resource, slot);
        node.style.cssText = position(minutes(slot.localStart), resource.slotMinutes);
        track.append(node);
      }
      const people = resource.capacity === 1 ? '1 person' : `Up to ${resource.capacity} people`;
      return element('div', { className: 'row' },
        element('div', { className: 'name', title: resource.description ?? '' },
          element('strong', { textContent: resource.name }), element('small', { textContent: people })),
        track);
    }));
}

function renderSlot(resource, slot) {
  if (slot.isAvailable) {
    const button = element('button', {
      type: 'button', className: 'slot', textContent: slot.localStart, onclick: () => openBooking(resource, slot),
    });
    button.setAttribute('aria-label', `Book ${resource.name} at ${slot.localStart}`);
    return button;
  }

  const mine = state.bookings.some(b => b.status === 'Active' && b.resourceId === resource.id
    && new Date(b.startsAt) < new Date(slot.endsAt) && new Date(slot.startsAt) < new Date(b.endsAt));
  const node = element('div', { className: `slot ${mine ? 'mine' : 'taken'}`, textContent: mine ? slot.localStart : '' });
  node.setAttribute('role', 'img');
  node.setAttribute('aria-label', `${resource.name} at ${slot.localStart}: ${mine ? 'your booking' : 'unavailable'}`);
  return node;
}

function renderBookings() {
  const root = $('#bookings');
  if (!state.session) {
    root.replaceChildren(element('p', { className: 'empty', textContent: 'Sign in to book a slot and see your bookings.' }));
    return;
  }
  if (state.bookings.length === 0) {
    root.replaceChildren(element('p', { className: 'empty', textContent: 'Nothing booked yet. Pick a free slot in the schedule.' }));
    return;
  }

  root.replaceChildren(element('ul', {}, ...state.bookings.map(booking => {
    const canCancel = booking.status === 'Active' && new Date(booking.startsAt) > new Date();
    return element('li', {},
      element('strong', { textContent: booking.resourceName }),
      element('span', { textContent: period(booking) }),
      canCancel
        ? element('button', { type: 'button', className: 'danger', textContent: 'Cancel booking', onclick: () => openCancel(booking) })
        : element('span', { className: 'state', textContent: booking.status === 'Active' ? 'Started' : 'Cancelled' }));
  })));
}

function period({ startsAt, endsAt, timeZoneId }) {
  const format = options => new Intl.DateTimeFormat('en-GB', { timeZone: timeZoneId, ...options });
  const time = format({ hour: '2-digit', minute: '2-digit' });
  const day = format({ weekday: 'short', day: 'numeric', month: 'short' }).format(new Date(startsAt));
  return `${day}, ${time.format(new Date(startsAt))}-${time.format(new Date(endsAt))}`;
}

// ---------- Dialogs

function openSignIn() {
  setMode(false);
  $('#sign-in form').reset();
  $('#sign-in').showModal();
}

function setMode(creating) {
  state.creating = creating;
  const form = $('#sign-in form');
  const title = creating ? 'Create an account' : 'Sign in';
  $('h2', form).textContent = title;
  $('.primary', form).textContent = title;
  $('#toggle-mode').textContent = creating ? 'I have an account' : 'Create an account';
  $('#name-field').hidden = !creating;
  form.displayName.required = creating;
  form.password.minLength = creating ? 8 : 0;
  form.password.autocomplete = creating ? 'new-password' : 'current-password';
  $('.error', form).textContent = '';
}

function confirm({ title, text, action, run }) {
  const dialog = $('#confirm');
  $('h2', dialog).textContent = title;
  $('#confirm-text').textContent = text;
  $('.primary', dialog).textContent = action;
  $('.error', dialog).textContent = '';
  $('form', dialog).onsubmit = submitHandler(dialog, run);
  dialog.showModal();
}

function openBooking(resource, slot) {
  if (!state.session) { openSignIn(); return; }
  confirm({
    title: `Book ${resource.name}`,
    text: period({ ...slot, timeZoneId: resource.timeZoneId }),
    action: 'Book',
    run: () => api('/bookings', {
      method: 'POST', body: { resourceId: resource.id, startsAt: slot.startsAt, endsAt: slot.endsAt },
    }),
  });
}

function openCancel(booking) {
  confirm({
    title: 'Cancel this booking?',
    text: `${booking.resourceName}, ${period(booking)}`,
    action: 'Cancel booking',
    run: () => api(`/bookings/${booking.id}/cancel`, { method: 'POST' }),
  });
}

function submitHandler(dialog, run) {
  return async event => {
    event.preventDefault();
    const button = $('.primary', dialog);
    button.disabled = true;
    $('.error', dialog).textContent = '';
    try {
      await run(event.target);
      dialog.close();
    } catch (error) {
      $('.error', dialog).textContent = error.message;
    } finally {
      button.disabled = false;
      refresh(); // also after a failure: the slot may have just been taken
    }
  };
}

// ---------- Data

function isoDate(date) {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
}

function shiftDay(days) {
  const [year, month, day] = state.date.split('-').map(Number);
  selectDate(isoDate(new Date(year, month - 1, day + days)));
}

function selectDate(date) {
  if (!date) return;
  state.date = date;
  refresh();
}

async function refresh() {
  const loadId = ++state.loadId;
  $('#date').value = state.date;
  try {
    const [resources, bookings] = await Promise.all([
      api('/resources'),
      state.session ? api('/bookings?pageSize=100') : { items: [] },
    ]);
    const rows = await Promise.all(resources.map(async resource => ({
      resource,
      slots: (await api(`/resources/${resource.id}/availability?date=${state.date}`)).slots,
    })));
    if (loadId !== state.loadId) return; // a newer refresh has started

    state.bookings = bookings.items;
    renderBoard(rows);
    renderBookings();
  } catch (error) {
    if (loadId !== state.loadId) return;
    if (error.status === 401) { refresh(); return; } // the session expired and is now cleared
    $('#board').replaceChildren(element('p', { className: 'name error', textContent: `Couldn't load the schedule. ${error.message}` }));
  }
}

$('#previous').onclick = () => shiftDay(-1);
$('#next').onclick = () => shiftDay(1);
$('#date').onchange = event => selectDate(event.target.value);
$('#toggle-mode').onclick = () => setMode(!state.creating);
document.querySelectorAll('[data-close]').forEach(button => { button.onclick = () => button.closest('dialog').close(); });
$('#sign-in form').onsubmit = submitHandler($('#sign-in'), async form => {
  const { email, password, displayName } = Object.fromEntries(new FormData(form));
  setSession(state.creating
    ? await api('/auth/register', { method: 'POST', body: { email, password, displayName } })
    : await api('/auth/login', { method: 'POST', body: { email, password } }));
});

renderAccount();
refresh();
