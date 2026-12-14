(() => {
  const body = document.body;
  const menuToggle = document.getElementById("menuToggle");
  const sidebarScrim = document.getElementById("sidebarScrim");

  const closeNav = () => body.classList.remove("nav-open");
  menuToggle?.addEventListener("click", () => body.classList.toggle("nav-open"));
  sidebarScrim?.addEventListener("click", closeNav);
  window.addEventListener("resize", () => {
    if (window.innerWidth > 920) closeNav();
  });

  const toast = document.getElementById("toast");
  const hideToast = () => {
    if (!toast) return;
    toast.style.opacity = "0";
    toast.style.transform = "translateY(8px)";
    window.setTimeout(() => toast.remove(), 180);
  };
  toast?.querySelector(".toast-close")?.addEventListener("click", hideToast);
  if (toast) window.setTimeout(hideToast, 5200);

  document.querySelectorAll("[data-dialog-open]").forEach((button) => {
    button.addEventListener("click", () => {
      const dialog = document.getElementById(button.dataset.dialogOpen);
      dialog?.showModal();
    });
  });

  document.querySelectorAll("[data-dialog-close]").forEach((button) => {
    button.addEventListener("click", () => button.closest("dialog")?.close());
  });

  document.querySelectorAll("dialog").forEach((dialog) => {
    dialog.addEventListener("click", (event) => {
      if (event.target === dialog && !dialog.classList.contains("confirm-dialog")) {
        dialog.close();
      }
    });
  });

  const confirmDialog = document.getElementById("confirmDialog");
  const confirmTitle = document.getElementById("confirmTitle");
  const confirmMessage = document.getElementById("confirmMessage");
  const confirmCancel = document.getElementById("confirmCancel");
  const confirmOk = document.getElementById("confirmOk");
  let pendingForm = null;
  let pendingSubmitter = null;

  document.addEventListener("submit", (event) => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement) || !form.dataset.confirm || form.dataset.confirmed === "1") {
      return;
    }
    event.preventDefault();
    pendingForm = form;
    pendingSubmitter = event.submitter;
    confirmTitle.textContent = form.dataset.confirmTitle || "确认执行此操作？";
    confirmMessage.textContent = form.dataset.confirm;
    confirmDialog?.showModal();
  });

  confirmCancel?.addEventListener("click", () => {
    pendingForm = null;
    pendingSubmitter = null;
    confirmDialog?.close();
  });

  confirmOk?.addEventListener("click", () => {
    if (!pendingForm) return;
    pendingForm.dataset.confirmed = "1";
    confirmDialog?.close();
    pendingForm.requestSubmit(pendingSubmitter || undefined);
    pendingForm = null;
    pendingSubmitter = null;
  });

  document.querySelectorAll("[data-account]").forEach((button) => {
    button.addEventListener("click", () => {
      const account = document.getElementById("Account");
      const password = document.getElementById("Password");
      if (account) account.value = button.dataset.account || "";
      if (password) password.value = button.dataset.password || "";
      account?.focus();
    });
  });

  document.querySelectorAll("[data-counter]").forEach((field) => {
    const target = document.querySelector(field.dataset.counter);
    const update = () => {
      if (target) target.textContent = `${field.value.length} 字`;
    };
    field.addEventListener("input", update);
    update();
  });

  document.querySelectorAll("input, textarea, select").forEach((field) => {
    field.addEventListener("blur", () => {
      if (field.matches(":invalid")) field.classList.add("input-validation-error");
      else field.classList.remove("input-validation-error");
    });
  });
})();
