(() => {
    const root = document.querySelector("[data-attendance-live]");
    if (!root) return;

    const serverNow = Number(root.dataset.serverNow);
    const clockOffset = Number.isFinite(serverNow) ? serverNow - Date.now() : 0;
    const updateStatuses = () => {
        const now = Date.now() + clockOffset;
        let working = 0;
        let absent = 0;

        root.querySelectorAll("[data-attendance-row]").forEach((row) => {
            const status = row.querySelector("[data-attendance-status]");
            if (!status) return;

            const start = Number(row.dataset.start);
            const end = Number(row.dataset.end);
            const clockIn = getRowTime(row, "clockIn");
            const clockOut = getRowTime(row, "clockOut");
            const active = row.dataset.active === "true";
            const markedAbsent = row.dataset.markedAbsent === "true";
            const lateMinutes = Number(row.dataset.lateMinutes) || 0;
            const clockInButton = row.querySelector("[data-clock-in-button]");
            if (clockInButton) {
                const opensAt = Number(row.dataset.clockInOpen);
                const canClockIn = active && clockIn === null && now >= opensAt && now < end;
                clockInButton.disabled = !canClockIn;
                const buttonLabel = clockInButton.querySelector("[data-clock-in-label]");
                if (buttonLabel) buttonLabel.textContent = canClockIn ? "Vào ca" : "Chưa đến giờ chấm";
            }
            const rollCall = row.querySelector("[data-rollcall]");
            if (rollCall) {
                rollCall.hidden = !(active && clockIn === null && now >= start);
                const resultSelect = rollCall.querySelector("[data-rollcall-result]");
                const lateField = rollCall.querySelector("[data-late-field]");
                const lateInput = rollCall.querySelector("[data-late-minutes]");
                if (resultSelect && lateField && lateInput && !resultSelect.dataset.bound) {
                    const updateLateInput = () => {
                        const isLate = resultSelect.value === "late";
                        lateField.hidden = !isLate;
                        lateInput.disabled = !isLate;
                        lateInput.required = isLate;
                    };
                    resultSelect.addEventListener("change", updateLateInput);
                    resultSelect.dataset.bound = "true";
                    updateLateInput();
                }
            }
            let code;
            let label;

            if (!active) {
                code = "Cancelled";
                label = "Ca đã hủy";
            } else if (markedAbsent) {
                code = "Absent";
                label = "Vắng mặt · đã điểm danh";
                absent++;
            } else if (clockIn === null) {
                if (now < start) {
                    code = "Upcoming";
                    label = "Sắp đến ca";
                } else if (now < end) {
                    code = "NotClockedIn";
                    label = root.dataset.manager === "true" ? "Chờ điểm danh" : "Đến giờ · chưa chấm vào";
                } else {
                    code = "Absent";
                    label = "Vắng · chưa chấm công";
                    absent++;
                }
            } else if (clockOut === null) {
                if (now > end) {
                    code = "MissingCheckout";
                    label = "Quá giờ · chưa chấm ra";
                } else {
                    code = "Working";
                    label = lateMinutes > 0 ? `Đang làm · trễ ${lateMinutes} phút` : "Đang trong ca";
                }
                working++;
            } else if (clockOut < end) {
                code = "LeftEarly";
                label = "Đã tan ca sớm";
            } else {
                code = "Complete";
                label = lateMinutes > 0 ? `Hoàn thành · trễ ${lateMinutes} phút` : "Hoàn thành";
            }

            status.className = `attendance-status status-${code}`;
            status.textContent = label;
        });

        setCounter("working", working);
        setCounter("absent", absent);
    };

    const getRowTime = (row, name) => {
        const value = row.dataset[name];
        if (value === undefined || value === "") return null;
        const parsed = Number(value);
        return Number.isFinite(parsed) ? parsed : null;
    };

    const setCounter = (name, value) => {
        const counter = root.querySelector(`[data-live-counter="${name}"] strong`);
        if (counter) counter.textContent = String(value);
    };

    updateStatuses();
    window.setInterval(() => {
        if (!document.hidden) updateStatuses();
    }, 15000);
})();
