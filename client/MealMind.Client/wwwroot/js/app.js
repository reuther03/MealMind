// Small JS helpers called from Blazor via IJSRuntime (replaces inline `eval` calls).
window.mealmind = {
    scrollToBottom: function () {
        window.scrollTo({ top: document.documentElement.scrollHeight, behavior: "auto" });
    }
};
