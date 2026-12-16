(() => {
    const summary = document.querySelector("[data-dashboard-summary]");
    const status = document.querySelector("[data-dashboard-status]");
    if (!summary || !status) {
        return;
    }

    const retryDelayMs = 5000;
    const offlineMessage = "Tự cập nhật đã ngắt. Bấm Xem báo cáo để lấy số liệu mới.";
    const liveMessage = "Đang theo dõi thay đổi đặt sân và thanh toán.";
    const reconnectingMessage = "Đang kết nối lại để tự cập nhật số liệu…";

    function showStatus(message) {
        status.hidden = false;
        if (status.textContent !== message) {
            status.textContent = message;
        }
    }

    if (!window.signalR) {
        showStatus(offlineMessage);
        return;
    }

    const connection = new signalR.HubConnectionBuilder()
        .withUrl(summary.dataset.hubUrl)
        .withAutomaticReconnect()
        .build();
    const facilityId = Number(summary.dataset.facilityId);
    let watching = false;
    let refreshing = false;
    let refreshQueued = false;
    let refreshRetry;

    async function refreshSummary() {
        refreshQueued = true;
        if (!watching || refreshing) {
            return;
        }

        clearTimeout(refreshRetry);
        refreshing = true;
        try {
            while (watching && refreshQueued) {
                refreshQueued = false;
                const response = await fetch(summary.dataset.dashboardSummary, { cache: "no-store" });
                if (response.redirected || [400, 401, 403, 404].includes(response.status)) {
                    await connection.stop();
                    return;
                }
                if (!response.ok) {
                    throw new Error("Dashboard summary unavailable.");
                }

                const html = await response.text();
                if (watching) {
                    summary.innerHTML = html;
                    showStatus(liveMessage);
                }
            }
        } catch {
            if (watching) {
                showStatus("Chưa lấy được số liệu mới. Đang thử lại…");
                refreshRetry = setTimeout(refreshSummary, retryDelayMs);
            }
        } finally {
            refreshing = false;
        }
    }

    async function watchFacility() {
        try {
            await connection.invoke("WatchFacility", facilityId);
            watching = true;
            await refreshSummary();
        } catch {
            if (connection.state === signalR.HubConnectionState.Connected) {
                await connection.stop();
            }
        }
    }

    async function start() {
        showStatus("Đang kết nối để tự cập nhật số liệu…");
        try {
            await connection.start();
        } catch {
            showStatus(reconnectingMessage);
            setTimeout(start, retryDelayMs);
            return;
        }
        await watchFacility();
    }

    connection.on("DashboardChanged", refreshSummary);
    connection.onreconnecting(() => {
        watching = false;
        showStatus(reconnectingMessage);
    });
    connection.onreconnected(watchFacility);
    connection.onclose(() => {
        watching = false;
        clearTimeout(refreshRetry);
        showStatus(offlineMessage);
    });
    start();
})();
