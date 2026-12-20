/* ─────────────────────────────────────────────────────────────
   Уведомления: значок с числом непрочитанных, выпадающее меню
   и действия на странице уведомлений.
   Вспомогательные функции csrfToken(), escapeHtml() и postForm()
   объявлены в common.js и здесь не повторяются.
   ───────────────────────────────────────────────────────────── */

/** Как часто обновлять число непрочитанных, миллисекунды. */
const NOTIF_POLL_INTERVAL = 15000;

/** Обновляет значок с числом непрочитанных в шапке и в нижней панели. */
async function refreshNotifCount() {
    const data = await getJson("/Notifications/UnreadCount");
    if (!data) return;

    const badge = document.getElementById("notifCount");
    if (badge) {
        badge.textContent = data.count;
        badge.style.display = data.count > 0 ? "inline-block" : "none";
    }

    const bottomBadge = document.getElementById("bottomNotifCount");
    if (bottomBadge) {
        bottomBadge.textContent = data.count;
        bottomBadge.style.display = data.count > 0 ? "block" : "none";
    }
}

/** Загружает последние уведомления в выпадающее меню. */
async function loadNotifDropdown() {
    const box = document.getElementById("notifDropdown");
    if (!box) return;

    const items = await getJson("/Notifications/Dropdown");
    if (!items) return;

    if (!items.length) {
        box.innerHTML = '<div class="notif-empty">Нет уведомлений</div>';
        return;
    }

    box.innerHTML =
        items
            .map(
                (n) => `
      <a class="notif-row ${n.isRead ? "" : "unread"}" href="${escapeHtml(n.url || "/Notifications")}" data-notif-id="${n.id}">
          <div>${escapeHtml(n.text)}</div>
          <div class="muted small">${escapeHtml(n.ago)}</div>
      </a>`,
            )
            .join("") +
        `<div class="notif-actions">
       <a href="/Notifications" class="notif-link">Все уведомления</a>
       <button id="notifMarkAll" class="notif-link" type="button">Прочитать все</button>
     </div>`;
}

/** Помечает одно уведомление прочитанным. */
async function markNotifRead(id) {
    await postForm("/Notifications/MarkRead", { id });
}

/** Помечает прочитанными все уведомления. */
async function markAllNotifsRead() {
    await postForm("/Notifications/MarkAllRead");
}

/** Удаляет все уведомления. */
async function clearAllNotifs() {
    await postForm("/Notifications/ClearAll");
}

/* ─── Один делегированный обработчик на все клики ─── */
document.addEventListener("click", async (e) => {
    // 1. Колокольчик: открываем меню и загружаем в него уведомления.
    if (e.target.closest("#notifBtn")) {
        await loadNotifDropdown();
        return;
    }

    // 2. Уведомление — в выпадающем меню или ссылка на странице уведомлений.
    //    Сначала отмечаем прочитанным, только потом переходим.
    const row = e.target.closest("[data-notif-id]");
    if (row) {
        e.preventDefault();
        await markNotifRead(row.dataset.notifId);

        const url = row.getAttribute("href");
        if (url) window.location.href = url;
        return;
    }

    // 3. «Прочитать все» в выпадающем меню.
    if (e.target.closest("#notifMarkAll")) {
        e.preventDefault();
        await markAllNotifsRead();
        await loadNotifDropdown();
        await refreshNotifCount();
        return;
    }

    // 4. «Отметить все прочитанными» на странице уведомлений.
    if (e.target.closest("#markAllRead")) {
        e.preventDefault();
        await markAllNotifsRead();
        location.reload();
        return;
    }

    // 5. «Очистить всё» на странице уведомлений.
    if (e.target.closest("#clearAllNotifs")) {
        e.preventDefault();
        if (!confirm("Вы уверены, что хотите удалить все уведомления?")) return;

        await clearAllNotifs();
        location.reload();
    }
});

document.addEventListener("DOMContentLoaded", () => {
    // Опрашиваем сервер только если пользователь авторизован — иначе значка нет.
    if (!document.getElementById("notifCount")) return;

    refreshNotifCount();
    setInterval(refreshNotifCount, NOTIF_POLL_INTERVAL);
});