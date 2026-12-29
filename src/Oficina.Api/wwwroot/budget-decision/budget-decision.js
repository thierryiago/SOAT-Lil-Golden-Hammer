const budgetIdPattern = /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i;

const decisions = {
  approve: {
    confirmation: "Confirma a aprovação do orçamento?",
    success: "Orçamento aprovado. A oficina vai executar o serviço."
  },
  reject: {
    confirmation: "Confirma a recusa do orçamento? A ordem de serviço será cancelada.",
    success: "Orçamento recusado. A ordem de serviço foi cancelada."
  }
};

const authenticationErrors = {
  400: "CPF inválido. Confira os números e tente de novo.",
  401: "Não foi possível confirmar o seu CPF. Confira os números ou fale com a oficina.",
  403: "O seu cadastro está inativo. Fale com a oficina."
};

const decisionErrors = {
  401: "A sua identificação não foi aceita. Tente de novo.",
  403: "Este orçamento não pertence ao CPF informado.",
  404: "Orçamento não encontrado. Confira o link do e-mail.",
  409: "Este orçamento já foi decidido ou substituído. Confira o e-mail mais recente ou fale com a oficina."
};

const authenticationUnavailable = "A identificação por CPF está indisponível. Tente mais tarde ou fale com a oficina.";
const decisionUnavailable = "Não foi possível registrar a decisão. Tente de novo ou fale com a oficina.";

const form = document.getElementById("decision-form");
const cpfInput = document.getElementById("cpf");
const message = document.getElementById("message");
const buttons = form.querySelectorAll("button");
const budgetId = new URLSearchParams(window.location.search).get("budgetId") ?? "";

function setFormEnabled(enabled) {
  cpfInput.disabled = !enabled;
  buttons.forEach(button => { button.disabled = !enabled; });
}

async function post(path, unavailableMessage, options = {}) {
  try {
    return await fetch(path, { method: "POST", ...options });
  } catch {
    throw new Error(unavailableMessage);
  }
}

async function authenticate(cpf) {
  const response = await post("../auth/cpf", authenticationUnavailable, {
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ cpf })
  });
  if (!response.ok) {
    throw new Error(authenticationErrors[response.status] ?? authenticationUnavailable);
  }

  const token = await response.json().catch(() => null);
  if (!token?.accessToken) {
    throw new Error(authenticationUnavailable);
  }

  return token.accessToken;
}

async function decide(decision, accessToken) {
  const response = await post(`../api/v1/budgets/${budgetId}/${decision}`, decisionUnavailable, {
    headers: { Authorization: `Bearer ${accessToken}` }
  });
  if (!response.ok) {
    throw new Error(decisionErrors[response.status] ?? decisionUnavailable);
  }
}

form.addEventListener("submit", async event => {
  event.preventDefault();
  const decision = event.submitter?.value ?? "";
  if (!Object.hasOwn(decisions, decision) || !window.confirm(decisions[decision].confirmation)) {
    return;
  }

  setFormEnabled(false);
  message.textContent = "Enviando...";
  try {
    await decide(decision, await authenticate(cpfInput.value.replace(/\D/g, "")));
    cpfInput.value = "";
    message.textContent = decisions[decision].success;
  } catch (error) {
    message.textContent = error.message;
    setFormEnabled(true);
  }
});

if (budgetIdPattern.test(budgetId)) {
  document.getElementById("budget-id").textContent = budgetId;
} else {
  setFormEnabled(false);
  message.textContent = "Link inválido. Abra o link do e-mail do orçamento ou fale com a oficina.";
}
