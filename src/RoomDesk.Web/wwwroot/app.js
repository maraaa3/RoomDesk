const state = {
  rooms: [],
  availabilityByRoomId: {},
  bookings: []
};

const $ = (sel) => document.querySelector(sel);

const EMAIL_PATTERN = /^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9-]+(\.[a-zA-Z0-9-]+)*\.[a-zA-Z]{2,}$/;
const NAME_PART_PATTERN = /^[\p{L}][\p{L}'-]{1,}$/u;

function formatDate(date) {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, "0");
  const d = String(date.getDate()).padStart(2, "0");
  return `${y}-${m}-${d}`;
}

function addDays(dateStr, days) {
  const d = new Date(`${dateStr}T00:00:00`);
  d.setDate(d.getDate() + days);
  return formatDate(d);
}

// set default check-in to 3 days from now and check-out 2 nights later
function setDefaultDates() {
  const today = formatDate(new Date());
  const checkIn = addDays(today, 3);
  const checkOut = addDays(checkIn, 2);

  $("#checkin").min = today;
  $("#checkin").value = checkIn;
  $("#checkout").min = addDays(checkIn, 1);
  $("#checkout").value = checkOut;
}

function showFormError(msg) {
  const err = $("#form-error");
  const ok = $("#form-success");
  ok.classList.add("hidden");
  if (!msg) {
    err.classList.add("hidden");
    err.textContent = "";
    return;
  }
  err.textContent = msg;
  err.classList.remove("hidden");
}

function showFormSuccess(msg) {
  const err = $("#form-error");
  const ok = $("#form-success");
  err.classList.add("hidden");
  ok.textContent = msg;
  ok.classList.remove("hidden");
}

function showBookingsStatus(msg, type = "info") {
  const el = $("#bookings-status");
  if (!msg) {
    el.classList.add("hidden");
    el.textContent = "";
    return;
  }
  el.className = `message ${type}`;
  el.textContent = msg;
}

function updateRoomCapacityHint() {
  const selectedId = Number($("#room-select").value);
  const room = state.rooms.find((r) => r.id === selectedId);
  const guestsInput = $("#guests");
  const hint = $("#guests-hint");

  if (!room) {
    guestsInput.max = "4";
    hint.textContent = "";
    return;
  }

  guestsInput.max = String(room.maxGuests);
  hint.textContent = `Capacity for ${room.name}: up to ${room.maxGuests} ${room.maxGuests === 1 ? "guest" : "guests"}.`;
}

// clear stale price estimate whenever inputs change so old totals are not misleading
function clearStaleQuote() {
  renderQuote(null);
}

function renderRooms() {
  const container = $("#rooms-list");
  const roomSelect = $("#room-select");
  const filterRoom = $("#filter-room");
  const selectedId = Number(roomSelect.value);

  container.innerHTML = "";

  if (roomSelect.options.length <= 1) {
    state.rooms.forEach((room) => {
      const opt = document.createElement("option");
      opt.value = room.id;
      opt.textContent = `${room.name} (${room.pricePerNight} RON/night, max ${room.maxGuests})`;
      roomSelect.appendChild(opt);

      const filterOpt = document.createElement("option");
      filterOpt.value = room.id;
      filterOpt.textContent = room.name;
      filterRoom.appendChild(filterOpt);
    });
  }

  state.rooms.forEach((room) => {
    const isSelected = room.id === selectedId;
    const typeClass = `type-${room.type.toLowerCase()}`;
    const isAvailable = state.availabilityByRoomId[room.id];
    let availBadge = "";
    if (typeof isAvailable === "boolean") {
      availBadge = isAvailable
        ? `<span class="avail-pill avail-free" data-testid="room-avail-${room.id}">Available</span>`
        : `<span class="avail-pill avail-booked" data-testid="room-avail-${room.id}">Booked</span>`;
    }

    const div = document.createElement("div");
    div.className = `room-item ${typeClass}${isSelected ? " selected" : ""}`;
    div.dataset.roomId = room.id;
    div.innerHTML = `
      <div>
        <div class="room-title-row">
          <h3>${room.name}</h3>
          <span class="room-tag tag-${room.type.toLowerCase()}">${room.type}</span>
          ${availBadge}
        </div>
        <p class="room-meta">${room.description} &middot; Up to ${room.maxGuests} ${room.maxGuests === 1 ? "guest" : "guests"}</p>
      </div>
      <div class="room-price">
        <strong>${room.pricePerNight} RON / night</strong>
        <button type="button" class="btn btn-pick${isSelected ? " is-selected" : ""} select-room-btn">${isSelected ? "Selected" : "Select"}</button>
      </div>
    `;

    const selectThisRoom = () => {
      roomSelect.value = String(room.id);
      clearStaleQuote();
      updateRoomCapacityHint();
      renderRooms();
    };

    div.addEventListener("click", selectThisRoom);
    div.querySelector(".select-room-btn").addEventListener("click", (ev) => {
      ev.stopPropagation();
      selectThisRoom();
    });
    container.appendChild(div);
  });
}

function renderQuote(quote) {
  const box = $("#quote-box");
  if (!quote) {
    box.classList.add("hidden");
    return;
  }
  $("[data-testid=quote-nights]").textContent = `${quote.nights} ${quote.nights === 1 ? "night" : "nights"}`;
  $("[data-testid=quote-base]").textContent = `${quote.baseAmount} RON`;
  $("[data-testid=quote-breakfast]").textContent = `${quote.breakfastAmount} RON`;
  $("[data-testid=quote-discount]").textContent = quote.discountAmount > 0
    ? `-${quote.discountAmount} RON (${quote.appliedDiscount})`
    : "0 RON";
  $("[data-testid=quote-total]").textContent = `${quote.totalPrice} RON`;
  box.classList.remove("hidden");
}

function renderBookings() {
  const list = $("#bookings-list");
  const count = $("#bookings-count");

  count.textContent = `${state.bookings.length} ${state.bookings.length === 1 ? "booking" : "bookings"}`;
  list.innerHTML = "";

  if (state.bookings.length === 0) {
    const empty = document.createElement("div");
    empty.className = "empty-state";
    empty.textContent = "No reservations found.";
    list.appendChild(empty);
    return;
  }

  state.bookings.forEach((b) => {
    const card = document.createElement("article");
    card.className = `booking-card${b.status === "Cancelled" ? " cancelled" : ""}`;
    card.dataset.testid = "booking-card";
    card.dataset.bookingId = b.id;

    const badgeClass = b.status === "Confirmed" ? "badge-confirmed" : "badge-cancelled";
    const cancelInfo = b.status === "Cancelled"
      ? `<p class="booking-details">Cancelled &middot; Fee: ${b.cancellationFee} RON &middot; Refund: ${b.refundAmount} RON</p>`
      : "";
    const discountInfo = b.appliedDiscount
      ? ` &middot; ${b.appliedDiscount}`
      : "";

    card.innerHTML = `
      <div class="booking-top">
        <span class="booking-ref">${b.referenceCode}</span>
        <span class="badge ${badgeClass}">${b.status}</span>
      </div>
      <p class="booking-details"><strong>${b.roomName}</strong></p>
      <p class="booking-details">${b.guestName} (${b.guestEmail}) &middot; ${b.guests} ${b.guests === 1 ? "guest" : "guests"}</p>
      <p class="booking-details">${b.checkIn} to ${b.checkOut} (${b.nights} ${b.nights === 1 ? "night" : "nights"})${b.includeBreakfast ? " &middot; Breakfast" : ""}${discountInfo}</p>
      ${cancelInfo}
      <div class="booking-footer">
        <strong>Total: ${b.totalPrice} RON</strong>
        ${b.status === "Confirmed" ? `<button type="button" class="btn btn-danger cancel-btn" aria-label="Cancel ${b.referenceCode}">Cancel booking</button>` : ""}
      </div>
    `;

    const cancelBtn = card.querySelector(".cancel-btn");
    if (cancelBtn) {
      cancelBtn.addEventListener("click", () => handleCancelBooking(b));
    }

    list.appendChild(card);
  });
}

async function loadRooms() {
  try {
    const res = await fetch("/api/rooms");
    if (!res.ok) throw new Error("Could not load rooms.");
    state.rooms = await res.json();
    await loadAvailability();
  } catch {
    showFormError("Failed to load available rooms from server.");
  }
}

// check which rooms are free or already booked for the selected dates
async function loadAvailability() {
  const checkIn = $("#checkin").value;
  const checkOut = $("#checkout").value;
  const hint = $("#availability-window");

  if (!checkIn || !checkOut || checkOut <= checkIn) {
    state.availabilityByRoomId = {};
    hint.textContent = "Select valid dates to check availability";
    renderRooms();
    return;
  }

  try {
    const params = new URLSearchParams({ checkIn, checkOut });
    const res = await fetch(`/api/rooms/availability?${params}`);
    if (!res.ok) {
      state.availabilityByRoomId = {};
      renderRooms();
      return;
    }
    const items = await res.json();
    state.availabilityByRoomId = {};
    items.forEach((item) => {
      state.availabilityByRoomId[item.room.id] = item.isAvailable;
    });
    hint.textContent = `${checkIn} to ${checkOut}`;
    renderRooms();
  } catch {
    state.availabilityByRoomId = {};
    renderRooms();
  }
}

async function loadSummary() {
  try {
    const res = await fetch("/api/summary");
    if (!res.ok) return;
    const summary = await res.json();
    $("[data-testid=stat-confirmed]").textContent = String(summary.confirmedCount);
    $("[data-testid=stat-cancelled]").textContent = String(summary.cancelledCount);
    $("[data-testid=stat-revenue]").textContent = `${summary.confirmedRevenue} RON`;
  } catch {
    // non-critical summary refresh
  }
}

// preserveStatus keeps the cancellation success banner visible while reloading the list
async function loadBookings(preserveStatus = false) {
  const roomId = $("#filter-room").value;
  const status = $("#filter-status").value;
  const params = new URLSearchParams();
  if (roomId) params.set("roomId", roomId);
  if (status) params.set("status", status);

  if (!preserveStatus) {
    showBookingsStatus("Loading reservations...", "info");
  }
  try {
    const url = params.toString() ? `/api/bookings?${params}` : "/api/bookings";
    const res = await fetch(url);
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
    state.bookings = await res.json();
    if (!preserveStatus) {
      showBookingsStatus("");
    }
    renderBookings();
  } catch {
    state.bookings = [];
    renderBookings();
    showBookingsStatus("Error loading reservations. Please try again later.", "error");
  }
}

function validateDatesAndGuests(checkIn, checkOut, guestsRaw) {
  if (!checkIn || !checkOut) {
    return "Please select both check-in and check-out dates.";
  }
  const guests = Number(guestsRaw);
  if (!Number.isInteger(guests) || guests < 1) {
    return "Guests must be a valid whole number (at least 1).";
  }
  return null;
}

function validateGuestContact(nameRaw, emailRaw) {
  const parts = nameRaw.trim().split(/\s+/).filter(Boolean);
  if (parts.length < 2 || !parts.every((p) => NAME_PART_PATTERN.test(p))) {
    return "Please enter both first and last name (at least 2 letters each).";
  }
  if (!EMAIL_PATTERN.test(emailRaw.trim())) {
    return "Please enter a valid email address (e.g. name@domain.com).";
  }
  return null;
}

async function handleCalculatePrice() {
  showFormError("");
  const roomId = $("#room-select").value;
  const checkIn = $("#checkin").value;
  const checkOut = $("#checkout").value;
  const guestsRaw = $("#guests").value;
  const includeBreakfast = $("#breakfast").checked;
  const promoCode = $("#promo-code").value.trim();

  if (!roomId) {
    renderQuote(null);
    showFormError("Please select a room first.");
    return;
  }

  const inputError = validateDatesAndGuests(checkIn, checkOut, guestsRaw);
  if (inputError) {
    renderQuote(null);
    showFormError(inputError);
    return;
  }

  const params = new URLSearchParams({
    roomId,
    checkIn,
    checkOut,
    guests: String(Number(guestsRaw)),
    includeBreakfast: String(includeBreakfast)
  });
  if (promoCode) params.set("promoCode", promoCode);

  try {
    const res = await fetch(`/api/quote?${params}`);
    const data = await res.json();
    if (!res.ok) {
      renderQuote(null);
      showFormError(data.error || "Could not calculate price.");
      return;
    }
    renderQuote(data);
  } catch {
    renderQuote(null);
    showFormError("Server error while calculating price.");
  }
}

async function handleCreateBooking(e) {
  e.preventDefault();
  showFormError("");

  const roomId = Number($("#room-select").value);
  if (!roomId) {
    showFormError("Please select a room.");
    return;
  }

  const checkIn = $("#checkin").value;
  const checkOut = $("#checkout").value;
  const guestsRaw = $("#guests").value;
  const guestName = $("#guest-name").value;
  const guestEmail = $("#guest-email").value;

  const stayError = validateDatesAndGuests(checkIn, checkOut, guestsRaw);
  if (stayError) {
    showFormError(stayError);
    return;
  }

  const contactError = validateGuestContact(guestName, guestEmail);
  if (contactError) {
    showFormError(contactError);
    return;
  }

  const payload = {
    roomId,
    guestName,
    guestEmail,
    checkIn,
    checkOut,
    guests: Number(guestsRaw),
    includeBreakfast: $("#breakfast").checked,
    promoCode: $("#promo-code").value.trim() || null
  };

  try {
    const res = await fetch("/api/bookings", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload)
    });
    const data = await res.json();
    if (!res.ok) {
      showFormError(data.error || "Could not create reservation.");
      return;
    }

    showFormSuccess(`Booking ${data.referenceCode} confirmed! Total: ${data.totalPrice} RON.`);
    renderQuote(null);
    $("#guest-name").value = "";
    $("#guest-email").value = "";
    $("#promo-code").value = "";
    $("#breakfast").checked = false;
    await Promise.all([loadBookings(), loadAvailability(), loadSummary()]);
  } catch {
    showFormError("Network error while submitting reservation.");
  }
}

async function handleCancelBooking(booking) {
  // ask for confirmation using a browser confirm dialog before sending the cancel request
  const confirmed = confirm(`Are you sure you want to cancel booking ${booking.referenceCode}?`);
  if (!confirmed) return;

  try {
    const res = await fetch(`/api/bookings/${booking.id}/cancel`, { method: "POST" });
    const data = await res.json();
    if (!res.ok) {
      showBookingsStatus(data.error || "Could not cancel booking.", "error");
      return;
    }
    showBookingsStatus(
      `Booking ${data.referenceCode} cancelled. Fee: ${data.cancellationFee} RON, Refund: ${data.refundAmount} RON.`,
      "success"
    );
    await Promise.all([loadBookings(true), loadAvailability(), loadSummary()]);
  } catch {
    showBookingsStatus("Network error while cancelling reservation.", "error");
  }
}

document.addEventListener("DOMContentLoaded", async () => {
  setDefaultDates();

  $("#room-select").addEventListener("change", () => {
    clearStaleQuote();
    updateRoomCapacityHint();
    renderRooms();
  });

  // keep check-out after check-in automatically when user moves check-in forward
  $("#checkin").addEventListener("change", () => {
    const checkIn = $("#checkin").value;
    if (checkIn) {
      const nextDay = addDays(checkIn, 1);
      $("#checkout").min = nextDay;
      if (!$("#checkout").value || $("#checkout").value <= checkIn) {
        $("#checkout").value = nextDay;
      }
    }
    clearStaleQuote();
    loadAvailability();
  });

  $("#checkout").addEventListener("change", () => {
    clearStaleQuote();
    loadAvailability();
  });

  $("#guests").addEventListener("input", clearStaleQuote);
  $("#breakfast").addEventListener("change", clearStaleQuote);
  $("#promo-code").addEventListener("input", clearStaleQuote);

  $("#quote-btn").addEventListener("click", handleCalculatePrice);
  $("#booking-form").addEventListener("submit", handleCreateBooking);
  $("#filter-room").addEventListener("change", () => loadBookings());
  $("#filter-status").addEventListener("change", () => loadBookings());
  $("#reset-filters-btn").addEventListener("click", () => {
    $("#filter-room").value = "";
    $("#filter-status").value = "";
    loadBookings();
  });

  await loadRooms();
  await Promise.all([loadBookings(), loadSummary()]);
});
