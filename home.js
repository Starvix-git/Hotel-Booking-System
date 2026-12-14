// Add provider details as text so listing data is never interpreted as HTML.
function addDetail(details, label, value) {
    const line = document.createElement("p");
    const strong = document.createElement("strong");
    strong.textContent = `${label}: `;
    line.append(strong, document.createTextNode(value || ""));
    details.appendChild(line);
}

// Show only providers returned by the database API, or explain when none match.
function renderProviders(container, providers, emptyMessage) {
    container.replaceChildren();

    if (providers.length === 0) {
        container.textContent = emptyMessage;
        return;
    }

    providers.forEach((provider) => {
        const details = document.createElement("article");
        details.className = "provider-detail";

        const name = document.createElement("h4");
        name.textContent = provider.name;
        details.appendChild(name);
        addDetail(details, "Service", provider.service);
        addDetail(details, "Location", provider.location);
        addDetail(details, "Contact", provider.contact);
        addDetail(details, "Email", provider.email);
        addDetail(details, "About", provider.about);
        addDetail(details, "Years of experience", provider.yearsOfExperience);
        container.appendChild(details);
    });
}

// Ask the C# API for real provider records matching the selected service/location.
async function findProviders(service, location) {
    const query = new URLSearchParams({ service });
    if (location) {
        query.set("location", location);
    }

    const response = await fetch(`/api/providers?${query.toString()}`);
    const responseText = await response.text();
    let result;
    try {
        result = responseText ? JSON.parse(responseText) : [];
    } catch {
        throw new Error(`The server returned an unreadable response (HTTP ${response.status}).`);
    }

    if (!response.ok) {
        throw new Error(result.message || `Could not load providers (HTTP ${response.status}).`);
    }
    return result;
}

// Search form: read its values, call the API, and show matching database listings.
const searchForm = document.getElementById("provider-search");
searchForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!searchForm.reportValidity()) {
        return;
    }

    const formData = new FormData(searchForm);
    const service = String(formData.get("service") || "");
    const location = String(formData.get("location") || "").trim();
    const message = document.getElementById("search-message");
    const results = document.getElementById("search-results");
    message.textContent = "Searching...";
    results.replaceChildren();

    try {
        const providers = await findProviders(service, location);
        message.textContent = `${providers.length} provider${providers.length === 1 ? "" : "s"} found.`;
        renderProviders(results, providers, "No registered providers match that service and location yet.");
    } catch (error) {
        message.textContent = error.message || "Could not search providers. Please try again.";
    }
});

// Each popular-service card loads only real database listings for that category.
document.querySelectorAll("[data-view-service]").forEach((button) => {
    button.addEventListener("click", async () => {
        const card = button.closest("[data-service]");
        const results = card.querySelector(".provider-results");
        const isOpen = !results.hidden;
        results.hidden = isOpen;
        if (isOpen) {
            button.textContent = "View providers";
            return;
        }

        results.hidden = false;
        results.textContent = "Loading providers...";
        button.textContent = "Hide providers";

        try {
            const providers = await findProviders(card.dataset.service, "");
            renderProviders(results, providers, "No providers are registered for this service yet.");
        } catch (error) {
            results.textContent = error.message || "Could not load providers. Please try again.";
        }
    });
});
