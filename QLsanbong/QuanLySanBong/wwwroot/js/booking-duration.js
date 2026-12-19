(() => {
    const scheduleForm = document.getElementById('courtScheduleForm');
    const durationInput = document.getElementById('durationValueInput');
    const durationPills = [...document.querySelectorAll('#durationPills .duration-pill')];
    const sessionTabs = [...document.querySelectorAll('#sessionTabs .session-tab')];
    const bookingForm = document.getElementById('slotBookingForm');
    const endTimeInput = document.getElementById('selectedEndTime');
    const selectedDateInput = document.getElementById('playDate');
    const bookButton = document.getElementById('bookSelectedSlot');
    const selectedSummary = document.getElementById('selectedSlotSummary');
    if (!scheduleForm || !durationInput) return;

    let scheduleIsStale = false;
    let activeSession = null;

    const formatMoney = amount => `${new Intl.NumberFormat('vi-VN').format(Math.round(amount))} đ`;
    const formatTime = totalMinutes => {
        const hours = Math.floor(totalMinutes / 60);
        const minutes = totalMinutes % 60;
        return `${String(hours).padStart(2, '0')}:${String(minutes).padStart(2, '0')}`;
    };

    const selectedSlot = () => bookingForm?.querySelector('input[name="gioBatDau"]:checked') ?? null;
    const durationOptionsFor = radio => {
        if (!radio._durationOptions) {
            try {
                radio._durationOptions = JSON.parse(radio.dataset.durationOptions || '[]');
            } catch {
                radio._durationOptions = [];
            }
        }
        return radio._durationOptions;
    };
    const statusLabel = status => ({
        'con-trong': 'Còn trống',
        'da-dat': 'Đã có người đặt',
        'da-qua-gio': 'Đã qua giờ',
        'qua-sat-gio': 'Cần đặt trước 1 tiếng',
        'ngoai-gio': 'Ngoài giờ hoạt động'
    }[status] || 'Không khả dụng');

    const updateSelectedSummary = radio => {
        if (!selectedSummary || !radio) return;
        const price = Number(radio.dataset.price || 0);
        selectedSummary.innerHTML = `<i class="bi bi-check-circle-fill"></i> ${radio.value} – ${radio.dataset.end} · ${formatMoney(price)}`;
    };

    const applySessionFilter = sessionKey => {
        activeSession = sessionKey;
        sessionTabs.forEach(tab => {
            const isActive = tab.dataset.session === sessionKey;
            tab.classList.toggle('is-active', isActive);
            tab.setAttribute('aria-selected', String(isActive));
        });
        document.querySelectorAll('.time-slot').forEach(card => {
            const visible = sessionKey === 'all' || card.dataset.session === sessionKey;
            card.hidden = !visible;
        });
    };

    const updateSlotPrices = () => {
        const duration = Number.parseInt(durationInput.value, 10) || 60;
        if (scheduleIsStale) return;

        const counts = { sang: 0, chieu: 0, toi: 0, all: 0 };

        document.querySelectorAll('.time-slot').forEach(card => {
            const radio = card.querySelector('input[name="gioBatDau"]');
            const priceLabel = card.querySelector('.slot-price');
            const timeLabel = card.querySelector('.slot-time');
            if (!radio || !priceLabel || !timeLabel) return;

            const [startHours, startMinutes] = radio.value.split(':').map(Number);
            const start = startHours * 60 + startMinutes;
            const end = start + duration;
            const option = durationOptionsFor(radio).find(item => item.phut === duration);
            const oldPrice = Number(radio.dataset.price || 0);
            const hasPrice = option?.trongGioHoatDong === true;
            const newPrice = hasPrice ? Number(option.tongTien) : 0;
            const available = option?.conTrong === true;

            if (available) {
                const sess = card.dataset.session;
                if (sess && counts[sess] !== undefined) counts[sess]++;
                counts.all++;
            }

            radio.dataset.end = formatTime(end);
            radio.dataset.price = String(newPrice);
            radio.disabled = !available;
            timeLabel.textContent = `${radio.value} – ${formatTime(end)}`;
            card.classList.toggle('slot-unavailable', !available);
            card.classList.toggle('slot-past', option?.trangThai === 'da-qua-gio' || option?.trangThai === 'qua-sat-gio');
            const status = card.querySelector('small');
            if (status) status.textContent = statusLabel(option?.trangThai);
            if (hasPrice && oldPrice !== newPrice) {
                priceLabel.textContent = formatMoney(newPrice);
                priceLabel.classList.remove('price-tick');
                void priceLabel.offsetWidth;
                priceLabel.classList.add('price-tick');
            } else if (!hasPrice) {
                priceLabel.textContent = '—';
            }

            if (radio.checked && !available) radio.checked = false;
        });

        Object.entries(counts).forEach(([key, count]) => {
            const badge = document.querySelector(`[data-session-count="${key}"]`);
            if (badge) badge.textContent = String(count);
        });

        if (!activeSession && sessionTabs.length > 0) {
            const preferred = ['sang', 'chieu', 'toi'].find(k => counts[k] > 0) || 'all';
            applySessionFilter(preferred);
        }

        const selected = selectedSlot();
        if (selected) {
            if (endTimeInput) endTimeInput.value = selected.dataset.end || '';
            if (bookButton) bookButton.disabled = false;
            updateSelectedSummary(selected);
        } else {
            if (endTimeInput) endTimeInput.value = '';
            if (bookButton) bookButton.disabled = true;
            if (selectedSummary) selectedSummary.innerHTML = '<i class="bi bi-info-circle"></i> Chọn một khung giờ còn trống để tiếp tục.';
        }
    };

    durationPills.forEach(pill => {
        pill.addEventListener('click', () => {
            durationInput.value = pill.dataset.duration || '60';
            durationPills.forEach(btn => {
                const active = btn === pill;
                btn.classList.toggle('is-active', active);
                btn.setAttribute('aria-pressed', String(active));
            });
            updateSlotPrices();
        });
    });

    sessionTabs.forEach(tab => {
        tab.addEventListener('click', () => applySessionFilter(tab.dataset.session || 'all'));
    });

    bookingForm?.querySelectorAll('input[name="gioBatDau"]').forEach(radio => {
        radio.addEventListener('change', () => {
            if (endTimeInput) endTimeInput.value = radio.dataset.end || '';
            if (bookButton) bookButton.disabled = false;
            updateSelectedSummary(radio);
        });
    });

    selectedDateInput?.addEventListener('change', () => {
        if (!selectedDateInput.value) return;
        if (!selectedDateInput.checkValidity()) {
            selectedDateInput.reportValidity();
            return;
        }
        scheduleIsStale = true;
        if (bookingForm) {
            bookingForm.querySelectorAll('input[name="gioBatDau"]').forEach(radio => {
                radio.checked = false;
                radio.disabled = true;
                radio.closest('.time-slot')?.classList.add('slot-unavailable');
            });
        }
        if (endTimeInput) endTimeInput.value = '';
        if (bookButton) bookButton.disabled = true;
        if (selectedSummary) selectedSummary.innerHTML = '<i class="bi bi-arrow-repeat"></i> Đang tải lịch sân cho ngày đã chọn…';
        scheduleForm.requestSubmit();
    });

    bookingForm?.addEventListener('submit', event => {
        const selected = selectedSlot();
        if (!selected || !selected.dataset.end || !endTimeInput) {
            event.preventDefault();
            if (selectedSummary) selectedSummary.textContent = 'Vui lòng chọn một khung giờ còn trống.';
            return;
        }

        endTimeInput.value = selected.dataset.end;
        if (bookButton) {
            bookButton.disabled = true;
            bookButton.innerHTML = '<i class="bi bi-arrow-repeat"></i> Đang mở chọn dịch vụ...';
        }
    });

    updateSlotPrices();
})();
