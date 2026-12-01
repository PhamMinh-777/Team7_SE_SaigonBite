const editor = document.querySelector("dialog.sb-editor");
for (const button of document.querySelectorAll("[data-editor]")) {
    button.addEventListener("click", () => {
        const data = button.dataset;
        const form = editor.querySelector("form");
        form.reset();
        editor.querySelector("h2").textContent = data.title;
        const values = { id: data.id || "", Name: data.name, Description: data.description,
            BrandId: data.brand, CategoryId: data.category, Price: data.price, IsAvailable: data.available };
        for (const [name, value] of Object.entries(values)) {
            if (value !== undefined) form.elements.namedItem(name).value = value;
        }
        const hubs = (data.hubs || "").split(",");
        for (const box of form.querySelectorAll("[name=HubIds]")) box.checked = hubs.includes(box.value);
        editor.showModal();
    });
}
editor.querySelector("[data-close]").addEventListener("click", () => editor.close());
for (const form of document.querySelectorAll("[data-deactivate]")) {
    form.addEventListener("submit", event => {
        if (!confirm("Deactivate this catalog entry?")) event.preventDefault();
    });
}
for (const toggle of document.querySelectorAll("[data-availability]")) {
    toggle.addEventListener("change", async () => {
        const desired = toggle.checked;
        const body = new FormData(toggle.form);
        body.set("available", String(desired));
        const error = document.querySelector("#availability-error");
        error.textContent = "";
        toggle.disabled = true;
        try {
            const response = await fetch(toggle.form.action, { method: "POST", body });
            if (!response.ok) throw new Error();
            const result = await response.json();
            toggle.checked = result.available;
            toggle.nextElementSibling.textContent = result.available ? "Available" : "Sold out";
        } catch {
            toggle.checked = !desired;
            error.textContent = "Could not confirm availability. Refresh to check the current state.";
        } finally {
            toggle.disabled = false;
        }
    });
}
