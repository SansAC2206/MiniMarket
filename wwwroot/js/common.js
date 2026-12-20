/* ─────────────────────────────────────────────────────────────
   Общие вспомогательные функции для всех страниц.
   Подключается в макете до остальных скриптов.
   ───────────────────────────────────────────────────────────── */

/** Возвращает токен защиты от подделки запросов из meta-тега в макете. */
function csrfToken() {
    return document.querySelector('meta[name="csrf-token"]')?.content ?? "";
}

/**
 * Показывает всплывающее уведомление внизу экрана.
 * @param {string} text Текст сообщения.
 * @param {string} type Тип оформления: info, success или error.
 */
function showToast(text, type = "info") {
    const el = document.createElement("div");
    el.className = "toast " + type;
    el.textContent = text; // textContent, а не innerHTML: текст не может вставить разметку
    document.body.appendChild(el);

    setTimeout(() => el.classList.add("show"), 10);
    setTimeout(() => {
        el.classList.remove("show");
        setTimeout(() => el.remove(), 300);
    }, 3000);
}

/**
 * Экранирует символы HTML в строке.
 * Нужна там, где значение подставляется через innerHTML.
 * Пустое значение превращается в пустую строку, поэтому функцию
 * можно вызывать и для необязательных полей.
 */
function escapeHtml(s) {
    if (!s) return "";
    return String(s).replace(/[&<>"']/g, (c) =>
        ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]
    );
}

/**
 * Отправляет POST-запрос с данными формы.
 * Добавляет два заголовка: токен защиты от подделки запросов и признак
 * AJAX-запроса. По второму признаку сервер отвечает 401 вместо
 * перенаправления на форму входа — иначе fetch пошёл бы по редиректу
 * и вместо JSON получил бы HTML страницы входа.
 */
async function postForm(url, data = {}) {
    const body = new FormData();
    for (const key in data) body.append(key, data[key]);

    return fetch(url, {
        method: "POST",
        body,
        headers: {
            RequestVerificationToken: csrfToken(),
            "X-Requested-With": "XMLHttpRequest",
        },
    });
}

/**
 * Запрашивает JSON методом GET.
 * @returns {Promise<any|null>} Данные или null, если запрос не удался.
 */
async function getJson(url) {
    try {
        const response = await fetch(url, {
            headers: { "X-Requested-With": "XMLHttpRequest" },
        });
        if (!response.ok) return null;
        return await response.json();
    } catch {
        return null;
    }
}

/** Признак того, что сервер вернул форму входа вместо ожидаемого JSON. */
function isJsonResponse(response) {
    const contentType = response.headers.get("content-type") || "";
    return contentType.includes("application/json");
}

/**
 * Подтверждение перед отправкой формы.
 *
 * Форма помечается атрибутом data-confirm, и его значение читается через
 * dataset. Так текст подтверждения не попадает внутрь атрибута onsubmit,
 * где кавычка в названии товара или имени пользователя сломала бы код
 * JavaScript (значение атрибута — это уже исходный текст, а не строка JS).
 */
document.addEventListener("submit", (e) => {
    const message = e.target.dataset?.confirm;
    if (message && !window.confirm(message)) {
        e.preventDefault();
    }
});