// Show form feedback using the shared message element on login and signup pages.
function showMessage(form, message, type) {
    const messageElement = form.querySelector(".auth-message");
    messageElement.textContent = message;
    messageElement.className = `auth-message ${type}`;
}

// Toggle a password field between hidden and visible text.
document.querySelectorAll("[data-toggle-target]").forEach((button) => {
    button.addEventListener("click", () => {
        const inputId = button.dataset.toggleTarget;
        const passwordInput = document.getElementById(inputId);
        if (!passwordInput) {
            return;
        }
        const isPassword = passwordInput.type === "password";
        passwordInput.type = isPassword ? "text" : "password";
        button.textContent = isPassword ? "Hide" : "Show";
    });
});

// Send login/signup data to the C# API; account data is stored in SQL Server, not localStorage.
document.querySelectorAll("[data-auth-form]").forEach((form) => {
    form.addEventListener("submit", async (event) => {
        event.preventDefault();

        if (!form.reportValidity()) {
            showMessage(form, "Please complete the form correctly.", "error");
            return;
        }

        const formData = new FormData(form);
        const isSignup = form.dataset.authForm === "signup";
        const payload = {
            email: String(formData.get("email") || "").trim(),
            password: String(formData.get("password") || "")
        };
        // Signup needs a display name; login only needs email and password.
        if (isSignup) {
            payload.name = String(formData.get("name") || "").trim();
        }

        const submitButton = form.querySelector('button[type="submit"]');
        submitButton.disabled = true;
        showMessage(form, isSignup ? "Creating your account..." : "Logging in...", "");

        try {
            // The browser stores the server's authentication cookie after a successful login.
            const response = await fetch(isSignup ? "/api/auth/signup" : "/api/auth/login", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                credentials: "same-origin",
                body: JSON.stringify(payload)
            });
            const responseText = await response.text();
            let result = {};
            if (responseText) {
                try {
                    result = JSON.parse(responseText);
                } catch {
                    throw new Error(`The server returned an unreadable response (HTTP ${response.status}).`);
                }
            }

            if (!response.ok) {
                const message = result.message || (response.status === 401
                    ? "Email or password is incorrect."
                    : response.status === 404 || response.status === 405
                        ? "This page is not connected to the ASP.NET API. Start the app and open http://localhost:5000/signup.html (not Live Server or a file URL)."
                    : response.status >= 500
                        ? "The server could not complete the request. Check that SQL Server is running and review the server terminal for details."
                        : `The request could not be completed (HTTP ${response.status}).`);
                throw new Error(message);
            }

            if (!result.message) {
                throw new Error("The server response did not include a result message. Please try again.");
            }

            showMessage(form, result.message, "success");
            window.setTimeout(() => {
                window.location.href = isSignup ? "login.html" : "INDEX.HTML";
            }, 700);
        } catch (error) {
            showMessage(form, error.message || "Could not connect to the server.", "error");
        } finally {
            submitButton.disabled = false;
        }
    });
});