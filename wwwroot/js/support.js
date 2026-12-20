/* ─────────────────────────────────────────────────────────────
   Чат поддержки: загрузка переписки, отправка сообщений
   и значок непрочитанных обращений у сотрудников.

   ВАЖНО: вспомогательные функции csrfToken(), escapeHtml() и postForm()
   объявлены в common.js, который подключается раньше этого файла.
   Повторять их здесь нельзя: объявление функции внутри блока (if)
   в нестрогом режиме ведёт себя по-разному в разных браузерах.
   ───────────────────────────────────────────────────────────── */

/** Как часто обновлять переписку, миллисекунды. */
const CHAT_POLL_INTERVAL = 3000;

const chat = document.querySelector(".chat");

if (chat) {
    const userId = chat.dataset.userId;
    const chatBody = document.getElementById("chatBody");
    const form = document.getElementById("chatForm");
    const input = document.getElementById("chatInput");

    /** Загружает переписку и перерисовывает её. */
    async function loadMessages() {
        const messages = await getJson("/Support/Poll?userId=" + encodeURIComponent(userId));
        if (!messages) return;

        chatBody.innerHTML = messages.map(renderMessage).join("");

        // Прокручиваем вниз, чтобы было видно последнее сообщение.
        chatBody.scrollTop = chatBody.scrollHeight;
    }

    /**
     * Возвращает разметку одного сообщения.
     * Стили плашки с контекстом заданы прямо здесь: в site.css такого правила нет.
     */
    function renderMessage(message) {
        let contextHtml = "";
        if (message.orderId) {
            contextHtml =
                `<div class="msg-context" style="font-size: 12px; background: #eef4ff; ` +
                `padding: 4px 8px; border-radius: 4px; margin-bottom: 4px; color: #2a5fbf;">` +
                `Заказ #${message.orderId}` +
                (message.productName ? ` • ${escapeHtml(message.productName)}` : "") +
                `</div>`;
        }

        return `
      <div class="msg ${message.isFromStaff ? "staff" : "user"}">
        <div class="msg-head">${escapeHtml(message.userName)} · ${escapeHtml(message.time)}</div>
        ${contextHtml}
        <div class="msg-text">${escapeHtml(message.text)}</div>
      </div>`;
    }

    form.addEventListener("submit", async (e) => {
        e.preventDefault();

        const text = input.value.trim();
        if (!text) return;

        const response = await postForm("/Support/Send", { userId, text });

        if (response.status === 401) {
            window.location.href = "/Account/Login?returnUrl=" + encodeURIComponent(location.pathname);
            return;
        }

        if (!response.ok) {
            showToast("Не удалось отправить сообщение", "error");
            return;
        }

        input.value = "";
        await loadMessages();
    });

    loadMessages();
    setInterval(loadMessages, CHAT_POLL_INTERVAL);
}

/** Обновляет значок с числом непрочитанных обращений у сотрудников. */
async function refreshSupportBadge() {
    const badge = document.getElementById("supportUnread");
    if (!badge) return;

    const data = await getJson("/Support/UnreadCount");
    if (!data) return;

    badge.textContent = data.count;
    badge.style.display = data.count > 0 ? "inline-block" : "none";
}

document.addEventListener("DOMContentLoaded", () => {
    if (!document.getElementById("supportUnread")) return;

    refreshSupportBadge();
    setInterval(refreshSupportBadge, 15000);
});