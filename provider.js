const form = document.getElementById("provider-form");
const messageElement = document.getElementById("form-message");

// Convert the form fields to JSON and submit the provider registration to the API.
form.addEventListener("submit", async (event) => {
  event.preventDefault();
  if (!form.reportValidity()) {
    messageElement.textContent = "Please complete all provider fields correctly.";
    return;
  }
//
  const formData = new FormData(form);
  const provider = {
    name: formData.get("name"),
    contact: formData.get("contact"),
    email: formData.get("email"),
    location: formData.get("location"),
    service: formData.get("service"),
    about: formData.get("about"),
    password: formData.get("password"),
    yearsOfExperience: formData.get("yearsOfExperience"),
  };

  messageElement.textContent = "Sending...";
  const submitButton = form.querySelector('button[type="submit"]');
  submitButton.disabled = true;

  // Show a clear message if the API rejects the data or cannot be reached.
  try {
    const response = await fetch("/api/providers", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(provider),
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
      throw new Error(result.message || (response.status >= 500
        ? "The server could not save the listing. Check that SQL Server is running and review the server terminal."
        : `The server could not accept the registration (HTTP ${response.status}).`));
    }

    if (!result.message) {
      throw new Error("The server response did not include a result message. Please try again.");
    }

    messageElement.textContent = result.message;
  } catch (error) {
    messageElement.textContent = `Could not send registration: ${error.message || "Check that the server is running."}`;
  } finally {
    submitButton.disabled = false;
  }
});