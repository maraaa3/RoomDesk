const state = {
  rooms: [],
  availabilityByRoomId: {},
  bookings: []
};

const $ = (sel) => document.querySelector(sel);

function formatDate(date) {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, "0");
  const d = String(date.getDate()).padStart(2, "0");
  return `${y}-${m}-${d}`;
}

// set default check-in to 3 days from now and check-out 2 nights later
function setDefaultDates() {
  const checkIn = new Date();
  checkIn.setDate(checkIn.getDate() + 3);
  const checkOut = new Date(checkIn);
  checkOut.setDate(checkOut.getDate() + 2);

  $("#checkin").value = formatDate(checkIn);
  $("#checkout").value = formatDate(checkOut);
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
    const typeKey = room.type.toLowerCase();
    const isAvailable = state.availabilityByRoomId[room.id];
    let availBadge = "";
    if (typeof isAvailable === "boolean") {
      availBadge = isAvailable
        ? `<span class="avail-pill avail-free" data-testid="room-avail-${room.id}">Available</span>`
        : `<span class="avail-pill avail-booked" data-testid="room-avail-${room.id}">Booked</span>`;
    }

    const div = document.createElement("div");
    div.className = `room-item type-${typeKey}${room.id === selectedId ? " selected" : ""}`;
    div.dataset.roomId = room.id;
    div.innerHTML = `
      <div>
        <div class="room-title-row">
          <h3>${room.name}</h3>
          <span class="room-tag tag-${typeKey}">${room.type}</span>
          ${availBadge}
        </div>
        <p class="room-meta">${room.description} &middot; Up to ${room.maxGuests} ${room.maxGuests === 1 ? "guest" : "guests"}</p>
      </div>
      <div class="room-price">
        <strong>${room.pricePerNight} RON / night</strong>
        <button type="button" class="btn btn-secondary btn-small select-room-btn">Select</button>
      </div>
    `;
    div.querySelector(".select-room-btn").addEventListener("click", () => {
      roomSelect.value = String(room.id);
      renderRooms();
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
    hint.textContent = `Availability for ${checkIn} → ${checkOut}`;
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
    // ignore non-critical summary error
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

async function handleCalculatePrice() {
  showFormError("");
  const roomId = $("#room-select").value;
  const checkIn = $("#checkin").value;
  const checkOut = $("#checkout").value;
  const guests = $("#guests").value;
  const includeBreakfast = $("#breakfast").checked;
  const promoCode = $("#promo-code").value.trim();

  if (!roomId) {
    renderQuote(null);
    showFormError("Please select a room first.");
    return;
  }

  const params = new URLSearchParams({
    roomId,
    checkIn,
    checkOut,
    guests,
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

  const payload = {
    roomId,
    guestName: $("#guest-name").value,
    guestEmail: $("#guest-email").value,
    checkIn: $("#checkin").value,
    checkOut: $("#checkout").value,
    guests: Number($("#guests").value),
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
  $("#room-select").addEventListener("change", renderRooms);
  $("#checkin").addEventListener("change", loadAvailability);
  $("#checkout").addEventListener("change", loadAvailability);
  $("#quote-btn").addEventListener("click", handleCalculatePrice);
  $("#booking-form").addEventListener("submit", handleCreateBooking);
  $("#filter-room").addEventListener("change", () => loadBookings());
  $("#filter-status").addEventListener("change", () => loadBookings());

  await loadRooms();
  await Promise.all([loadBookings(), loadSummary()]);
});
