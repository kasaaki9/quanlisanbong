(() => {
    const scheduleForm = document.getElementById('courtScheduleForm');
    const durationSlider = document.getElementById('durationSlider');
    const durationValue = document.getElementById('durationValue');
    const durationControl = durationSlider?.closest('.duration-control');
    const bookingForm = document.getElementById('slotBookingForm');
    const endTimeInput = document.getElementById('selectedEndTime');
    const bookButton = document.getElementById('bookSelectedSlot');
    const selectedSummary = document.getElementById('selectedSlotSummary');
    if (!scheduleForm || !durationSlider || !durationValue) return;

    const formatMoney = amount => `${new Intl.NumberFormat('vi-VN').format(Math.round(amount))} đ`;
    const formatDuration = minutes => {
        const hours = Math.floor(minutes / 60);
        const remainder = minutes % 60;
        if (hours && remainder) return `${hours} tiếng ${remainder} phút`;
        if (hours) return `${hours} tiếng`;
        return `${minutes} phút`;
    };
    const formatTime = totalMinutes => {
        const hours = Math.floor(totalMinutes / 60);
        const minutes = totalMinutes % 60;
        return `${String(hours).padStart(2, '0')}:${String(minutes).padStart(2, '0')}`;
    };

    const selectedSlot = () => bookingForm?.querySelector('input[name="gioBatDau"]:checked') ?? null;

    const updateSlotPrices = () => {
        const duration = Number.parseInt(durationSlider.value, 10);
        const rangeMin = Number.parseInt(durationSlider.min, 10);
        const rangeMax = Number.parseInt(durationSlider.max, 10);
        const progress = ((duration - rangeMin) / (rangeMax - rangeMin)) * 100;
        durationSlider.style.setProperty('--range-progress', `${progress}%`);
        durationSlider.closest('.duration-control')?.classList.toggle('is-max', duration >= rangeMax);
        durationValue.value = formatDuration(duration);
        durationValue.textContent = formatDuration(duration);

        document.querySelectorAll('.time-slot').forEach(card => {
            const radio = card.querySelector('input[name="gioBatDau"]');
            const priceLabel = card.querySelector('.slot-price');
            const timeLabel = card.querySelector('.slot-time');
            if (!radio || !priceLabel || !timeLabel) return;

            const [startHours, startMinutes] = radio.value.split(':').map(Number);
            const start = startHours * 60 + startMinutes;
            const end = start + duration;
            const oldPrice = Number(radio.dataset.price || 0);
            const hourlyPrice = Number(radio.dataset.hourlyPrice || 0);
            const newPrice = Math.round(hourlyPrice * duration / 60);

            radio.dataset.end = formatTime(end);
            radio.dataset.price = String(newPrice);
            timeLabel.textContent = `${radio.value} – ${formatTime(end)}`;
            if (oldPrice !== newPrice) {
                priceLabel.textContent = formatMoney(newPrice);
                priceLabel.classList.remove('price-tick');
                void priceLabel.offsetWidth;
                priceLabel.classList.add('price-tick');
            }
        });

        const selected = selectedSlot();
        if (selected) updateSelectedSummary(selected);
    };

    const updateSelectedSummary = radio => {
        if (!selectedSummary || !radio) return;
        const price = Number(radio.dataset.price || 0);
        selectedSummary.innerHTML = `<i class="bi bi-check-circle-fill"></i> ${radio.value} – ${radio.dataset.end} · ${formatMoney(price)}`;
    };

    durationSlider.addEventListener('input', updateSlotPrices);
    durationSlider.addEventListener('pointerdown', () => durationControl?.classList.add('is-dragging'));
    window.addEventListener('pointerup', () => durationControl?.classList.remove('is-dragging'));
    durationSlider.addEventListener('pointercancel', () => durationControl?.classList.remove('is-dragging'));
    durationSlider.addEventListener('blur', () => durationControl?.classList.remove('is-dragging'));
    durationSlider.addEventListener('change', () => {
        scheduleForm.requestSubmit();
    });
    bookingForm?.querySelectorAll('input[name="gioBatDau"]').forEach(radio => {
        radio.addEventListener('change', () => {
            if (endTimeInput) endTimeInput.value = radio.dataset.end || '';
            if (bookButton) bookButton.disabled = false;
            updateSelectedSummary(radio);
        });
    });
    bookingForm?.addEventListener('submit', event => {
        const selected = selectedSlot();
        if (!selected || !selected.dataset.end || !endTimeInput) {
            event.preventDefault();
            if (selectedSummary) selectedSummary.textContent = 'Vui lòng chọn một khung giờ còn trống.';
            return;
        }

        // Set the query value again at submit time so booking never falls back to a page refresh.
        endTimeInput.value = selected.dataset.end;
        if (bookButton) {
            bookButton.disabled = true;
            bookButton.innerHTML = '<i class="bi bi-arrow-repeat"></i> Đang mở chọn dịch vụ...';
        }
    });

    updateSlotPrices();
})();
