/* ─────────────────────────────────────────────────────────────
   Список сравнения: добавление и удаление товаров.
   Токен защиты от подделки запросов передаётся в заголовке
   RequestVerificationToken — это имя по умолчанию для ASP.NET Core.
   ───────────────────────────────────────────────────────────── */

/** Показывает число товаров в сравнении в шапке и в нижней панели. */
function updateCompareBadge(count) {
    const badge = document.getElementById("compareCount");
    if (badge) {
        badge.textContent = count;
        badge.style.display = count ? "inline-block" : "none";
    }

    const bottomBadge = document.getElementById("bottomCompareCount");
    if (bottomBadge) {
        bottomBadge.textContent = count;
        bottomBadge.style.display = count ? "block" : "none";
    }
}

document.addEventListener("click", async (e) => {
    const button = e.target.closest(".compare-btn");
    if (!button) return;

    e.preventDefault();

    const body = new FormData();
    body.append("productId", button.dataset.id);

    const response = await fetch("/Compare/Toggle", {
        method: "POST",
        body,
        headers: { RequestVerificationToken: csrfToken() },
    });

    if (!response.ok) return;

    const data = await response.json();
    if (!data.ok) {
        showToast(data.error || "Не удалось изменить список сравнения", "error");
        return;
    }

    button.dataset.active = data.added ? "true" : "false";
    button.textContent = data.added ? "✓ В сравнении" : "⇄ Сравнить";

    updateCompareBadge(data.count);
    showToast(data.added ? "Добавлено в сравнение" : "Удалено из сравнения", "info");
});

// При загрузке страницы показываем актуальное число товаров в сравнении.
document.addEventListener("DOMContentLoaded", async () => {
    if (!document.getElementById("compareCount")) return;

    try {
        const response = await fetch("/Compare/Count");
        if (!response.ok) return;

        const data = await response.json();
        updateCompareBadge(data.count);
    } catch {
        // Значок просто останется скрытым.
    }
});