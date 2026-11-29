// The simple password in front of the online game (29 Nov, his words: "If you want to have it behind a simple password ok").
// The browser asks for a name and a password; any name works, the password is the Pages secret GAME_PASSWORD
// (wrangler pages secret put GAME_PASSWORD --project-name hollowtide), never written in the repository.
// With no secret set, the page is open as before.
export async function onRequest({ request, env, next }) {
  const want = env.GAME_PASSWORD;
  if (!want) return next();
  const auth = request.headers.get("Authorization") || "";
  if (auth.startsWith("Basic ")) {
    let given = "";
    try { given = atob(auth.slice(6)); } catch (e) { given = ""; }
    const pass = given.slice(given.indexOf(":") + 1);
    if (pass === want) return next();
  }
  return new Response("Feed the Towers: this game needs its password.", {
    status: 401,
    headers: { "WWW-Authenticate": 'Basic realm="Feed the Towers", charset="UTF-8"', "Cache-Control": "no-store" },
  });
}
