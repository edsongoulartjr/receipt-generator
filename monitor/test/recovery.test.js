import assert from 'node:assert/strict';
import { test } from 'node:test';
import { run } from '../src/recovery.js';

const HEALTH = 'https://api.test/health';
const HOOK = 'https://render.test/deploy?key=segredo';
const MINUTE = 60_000;

function setup({ hookStatus = 200 } = {}) {
  const store = new Map();
  const world = {
    api: 200, time: Date.UTC(2027, 0, 1), deploys: 0, checks: 0, writes: 0, logs: [], failWrites: false,
  };
  const env = {
    API_HEALTH_URL: HEALTH,
    RENDER_DEPLOY_HOOK_URL: HOOK,
    STATE: {
      get: async (key) => JSON.parse(store.get(key) ?? 'null'),
      put: async (key, value) => {
        if (world.failWrites) throw new Error('KV indisponível');
        world.writes++;
        store.set(key, value);
      },
    },
  };
  const deps = {
    fetch: async (url) => {
      if (url === HOOK) {
        world.deploys++;
        if (hookStatus instanceof Error) throw hookStatus;
        return new Response('{}', { status: hookStatus });
      }
      world.checks++;
      const status = typeof world.api === 'function' ? world.api(world.checks) : world.api;
      if (status instanceof Error) throw status;
      return new Response('', { status });
    },
    sleep: async () => {},
    now: () => world.time,
    log: (message) => world.logs.push(message),
  };
  const tick = async (minutes = 5) => {
    const result = await run(env, deps);
    world.time += minutes * MINUTE;
    return result;
  };
  return { world, env, tick };
}

test('API no ar: não faz deploy nem grava estado', async () => {
  const { world, tick } = setup();
  assert.equal(await tick(), 'up');
  assert.equal(world.checks, 1);
  assert.equal(world.writes, 0);
});

test('falha passageira dentro da mesma execução é ignorada', async () => {
  const { world, tick } = setup();
  world.api = (n) => (n < 3 ? 502 : 200);
  assert.equal(await tick(), 'up');
  assert.equal(world.deploys, 0);
});

test('só faz deploy na segunda execução seguida com falha', async () => {
  const { world, tick } = setup();
  world.api = 503;
  assert.equal(await tick(), 'waiting');
  assert.equal(world.deploys, 0);
  assert.equal(await tick(), 'deployed');
  assert.equal(world.deploys, 1);
});

test('uma recuperação entre falhas zera a contagem', async () => {
  const { world, tick } = setup();
  world.api = 503;
  await tick();
  world.api = 200;
  await tick();
  world.api = 503;
  assert.equal(await tick(), 'waiting');
  assert.equal(world.deploys, 0);
});

test('timeout e erro de rede contam como fora do ar', async () => {
  const { world, tick } = setup();
  world.api = new DOMException('tempo esgotado', 'TimeoutError');
  await tick();
  assert.equal(await tick(), 'deployed');
});

test('resposta 4xx não dispara deploy', async () => {
  const { world, tick } = setup();
  world.api = 403;
  for (let i = 0; i < 5; i++) assert.equal(await tick(), 'unknown');
  assert.equal(world.deploys, 0);
});

test('queda de 13 horas: no máximo 3 deploys, com 30 minutos entre eles', async () => {
  const { world, tick } = setup();
  world.api = 503;
  const times = [];
  for (let i = 0; i < 13 * 12; i++) {
    const time = world.time;
    if ((await tick()) === 'deployed') times.push(time);
  }
  assert.equal(times.length, 3);
  assert.ok(times[1] - times[0] >= 30 * MINUTE);
  assert.ok(times[2] - times[1] >= 30 * MINUTE);
});

test('o limite diário vale mesmo se a API voltar e cair de novo, e é liberado depois de 24 h', async () => {
  const { world, tick } = setup();
  for (let i = 0; i < 5; i++) {
    world.api = 503;
    await tick();
    await tick();
    world.api = 200;
    await tick(60);
  }
  assert.equal(world.deploys, 3);
  world.time += 24 * 60 * MINUTE;
  world.api = 503;
  await tick();
  assert.equal(await tick(), 'deployed');
});

test('deploy recusado também conta no limite', async () => {
  const { world, tick } = setup({ hookStatus: 409 });
  world.api = 503;
  await tick();
  assert.equal(await tick(), 'deploy-failed');
  for (let i = 0; i < 100; i++) await tick();
  assert.equal(world.deploys, 3);
});

test('sem conseguir gravar o estado, não faz deploy', async () => {
  const { world, tick } = setup();
  world.api = 503;
  await tick();
  world.failWrites = true;
  await assert.rejects(tick());
  assert.equal(world.deploys, 0);
});

test('a URL secreta do deploy não aparece nos logs', async () => {
  const { world, tick } = setup({ hookStatus: new TypeError(`falha ao chamar ${HOOK}`) });
  world.api = 503;
  await tick();
  assert.equal(await tick(), 'deploy-failed');
  assert.ok(!world.logs.join().includes('segredo'));
});

test('sem os secrets, falha com uma mensagem clara', async () => {
  const { env, tick } = setup();
  delete env.RENDER_DEPLOY_HOOK_URL;
  await assert.rejects(tick(), /RENDER_DEPLOY_HOOK_URL/);
});
