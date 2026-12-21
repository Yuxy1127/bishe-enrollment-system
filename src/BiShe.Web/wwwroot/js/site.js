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

  // 读取 ASP.NET Core 根据 DataAnnotations 输出的 data-val-* 规则及 HTML5 约束，
  // 在失焦、输入和提交时即时提示。客户端校验只改善体验，服务端 ModelState 和业务校验仍是安全边界。
  const validationFields = (form) =>
    Array.from(form.elements).filter(
      (field) =>
        ["INPUT", "TEXTAREA", "SELECT"].includes(field.tagName) &&
        field.type !== "hidden" &&
        !field.disabled
    );

  const validationMessage = (field) => {
    const value = field.type === "checkbox"
      ? (field.checked ? "true" : "")
      : field.value.trim();

    if (field.dataset.valRequired && !value) {
      return field.dataset.valRequired;
    }
    if (
      field.dataset.valMinlength &&
      value.length < Number(field.dataset.valMinlengthMin || 0)
    ) {
      return field.dataset.valMinlength;
    }
    if (field.dataset.valLength) {
      const min = Number(field.dataset.valLengthMin || 0);
      const max = Number(field.dataset.valLengthMax || Number.MAX_SAFE_INTEGER);
      if (value.length < min || value.length > max) {
        return field.dataset.valLength;
      }
    }
    if (field.dataset.valRange) {
      const number = Number(value);
      const min = Number(field.dataset.valRangeMin || Number.MIN_SAFE_INTEGER);
      const max = Number(field.dataset.valRangeMax || Number.MAX_SAFE_INTEGER);
      if (value && (number < min || number > max)) {
        return field.dataset.valRange;
      }
    }
    if (
      field.dataset.valEmail &&
      value &&
      !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value)
    ) {
      return field.dataset.valEmail;
    }
    if (field.dataset.valEqualto && value) {
      const otherName = (field.dataset.valEqualtoOther || "").replace(/^\*\./, "");
      const other = otherName ? field.form?.elements.namedItem(otherName) : null;
      if (other && other.value !== field.value) {
        return field.dataset.valEqualto;
      }
    }

    if (field.validity.valueMissing) {
      return "此项为必填项。";
    }
    if (field.validity.tooShort) {
      return `至少输入 ${field.minLength} 个字符。`;
    }
    if (field.validity.tooLong) {
      return `最多输入 ${field.maxLength} 个字符。`;
    }
    if (field.validity.rangeUnderflow) {
      return `数值不能小于 ${field.min}。`;
    }
    if (field.validity.rangeOverflow) {
      return `数值不能大于 ${field.max}。`;
    }
    if (field.validity.typeMismatch) {
      return "请输入有效的内容格式。";
    }
    return "";
  };

  const errorElement = (field, create = false) => {
    const container = field.closest(".field, .check-row");
    let error =
      container?.querySelector(".field-error, .client-field-error") ||
      Array.from(field.form?.querySelectorAll("[data-valmsg-for]") || []).find(
        (element) => element.dataset.valmsgFor === field.name
      );
    if (!error && create) {
      error = document.createElement("span");
      error.className = "field-error client-field-error";
      field.insertAdjacentElement("afterend", error);
    }
    return error || null;
  };

  const validateField = (field) => {
    const message = validationMessage(field);
    field.classList.toggle("input-validation-error", Boolean(message));
    field.setAttribute("aria-invalid", message ? "true" : "false");
    const error = errorElement(field, Boolean(message));
    if (error) {
      error.textContent = message;
      error.classList.toggle("field-validation-error", Boolean(message));
      error.classList.toggle("field-validation-valid", !message);
    }
    return !message;
  };

  const validateForm = (form) => {
    let valid = true;
    let firstInvalid = null;
    validationFields(form).forEach((field) => {
      field.dataset.validationTouched = "1";
      if (!validateField(field)) {
        valid = false;
        firstInvalid ||= field;
      }
    });
    firstInvalid?.focus();
    return valid;
  };

  document.querySelectorAll("form").forEach((form) => {
    validationFields(form).forEach((field) => {
      const hasRules =
        field.dataset.val === "true" ||
        field.required ||
        field.minLength > 0 ||
        field.maxLength > 0;
      if (!hasRules) return;
      field.addEventListener("blur", () => {
        field.dataset.validationTouched = "1";
        validateField(field);
      });
      const validateAfterTouch = () => {
        if (field.dataset.validationTouched === "1") {
          validateField(field);
        }
      };
      // 失焦后标记为已触碰，之后输入时实时更新提示，避免用户尚未填写就立即报错。
      field.addEventListener("input", validateAfterTouch);
      field.addEventListener("change", validateAfterTouch);
    });
  });

  // UI-SPEC-03/05 提交边界：先执行即时校验并阻止非法提交，再对删除、退出、停用等操作弹出统一确认框。
  document.addEventListener("submit", (event) => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement)) {
      return;
    }
    if (!validateForm(form)) {
      event.preventDefault();
      return;
    }
    if (!form.dataset.confirm || form.dataset.confirmed === "1") {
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

})();
