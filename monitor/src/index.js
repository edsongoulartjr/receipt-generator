import { run } from './recovery.js';

export default {
  async scheduled(_controller, env) {
    await run(env, {
      fetch: (...args) => fetch(...args),
      sleep: (ms) => new Promise((resolve) => setTimeout(resolve, ms)),
      now: () => Date.now(),
      log: (message) => console.log(message),
    });
  },
};
