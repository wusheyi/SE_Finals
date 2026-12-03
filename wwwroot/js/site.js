document.querySelectorAll("[data-demo-account]").forEach(button => {
    button.addEventListener("click", () => {
        const studentId = document.getElementById("StudentId");
        if (!studentId) return;

        studentId.value = button.dataset.demoAccount;
        document.getElementById("Password")?.focus();
    });
});
