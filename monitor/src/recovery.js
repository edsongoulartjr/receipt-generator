// Regras da recuperação automática: quando a API fica fora do ar, pede um novo deploy ao Render.

const MINUTE = 60_000;
const DAY = 24 * 60 * MINUTE;
const STATE_KEY = 'state';

export const RULES = {
  checksPerRun: 3,
  waitBetweenChecks: 20_000,
  // Uma API dormindo no plano gratuito leva até 60 s para acordar
  checkTimeout: 70_000,
  // Execuções seguidas com falha antes de agir: evita reagir à troca de versão de um deploy normal
  failedRunsBeforeDeploy: 2,
  // Dá tempo de o deploy terminar antes de tentar outro
  deployInterval: 30 * MINUTE,
  // Cada deploy gasta minutos de build do plano gratuito
  maxDeploysPerDay: 3,
};

/** "up", "down" ou "unknown" (resposta 4xx: a API ou o Render respondeu, e um deploy não resolveria). */
async function checkOnce(url, fetch) {
  try {
    const response = await fetch(url, {
      redirect: 'manual',
      signal: AbortSignal.timeout(RULES.checkTimeout),
    });
    await response.body?.cancel();
    if (response.ok) return { status: 'up', detail: response.status };
    return { status: response.status >= 500 ? 'down' : 'unknown', detail: response.status };
  } catch (error) {
    return { status: 'down', detail: error.name };
  }
}

async function checkApi(url, { fetch, sleep }) {
  let result;
  for (let i = 0; i < RULES.checksPerRun; i++) {
    if (i > 0) await sleep(RULES.waitBetweenChecks);
    result = await checkOnce(url, fetch);
    if (result.status !== 'down') return result;
  }
  return result;
}

export async function run(env, { fetch, sleep, now, log }) {
  if (!env.API_HEALTH_URL || !env.RENDER_DEPLOY_HOOK_URL) {
    throw new Error('Cadastre os secrets API_HEALTH_URL e RENDER_DEPLOY_HOOK_URL.');
  }

  const api = await checkApi(env.API_HEALTH_URL, { fetch, sleep });
  const saved = (await env.STATE.get(STATE_KEY, 'json')) ?? { failedRuns: 0, deploys: [] };

  if (api.status !== 'down') {
    if (api.status === 'unknown') log(`Resposta inesperada da API (${api.detail}); nenhuma ação.`);
    if (saved.failedRuns > 0) {
      log('A API voltou a responder.');
      await env.STATE.put(STATE_KEY, JSON.stringify({ ...saved, failedRuns: 0 }));
    }
    return api.status;
  }

  const failedRuns = saved.failedRuns + 1;
  const deploys = saved.deploys.filter((time) => now() - time < DAY);
  const lastDeploy = Math.max(0, ...deploys);

  let blocked;
  if (failedRuns < RULES.failedRunsBeforeDeploy) blocked = 'aguardando confirmar na próxima execução';
  else if (deploys.length >= RULES.maxDeploysPerDay) blocked = 'limite diário de deploys atingido';
  else if (now() - lastDeploy < RULES.deployInterval) blocked = 'aguardando o último deploy';

  // Grava antes de chamar o Render: se a gravação falhar, não há deploy sem contagem.
  await env.STATE.put(
    STATE_KEY,
    JSON.stringify({ failedRuns, deploys: blocked ? deploys : [...deploys, now()] }),
  );

  if (blocked) {
    log(`API fora do ar (${api.detail}), falha ${failedRuns}: ${blocked}.`);
    return 'waiting';
  }

  let result;
  try {
    const response = await fetch(env.RENDER_DEPLOY_HOOK_URL, {
      method: 'POST',
      signal: AbortSignal.timeout(30_000),
    });
    await response.body?.cancel();
    result = { ok: response.ok, detail: response.status };
  } catch (error) {
    // Só o nome: a mensagem poderia conter a URL secreta
    result = { ok: false, detail: error.name };
  }

  log(
    `API fora do ar (${api.detail}). Deploy ${deploys.length + 1}/${RULES.maxDeploysPerDay} em 24 h: ` +
      `${result.ok ? 'aceito' : 'recusado'} pelo Render (${result.detail}).`,
  );
  return result.ok ? 'deployed' : 'deploy-failed';
}
