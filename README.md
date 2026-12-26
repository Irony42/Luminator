# Effets lumineux pour Razer Ornata Chroma

Des effets lumineux faits maison pour un clavier Razer Ornata Chroma (AZERTY), joués par le SDK Chroma de Razer. Synapse 4 doit être installé.

Effets retenus : Feu de camp, Aurore boréale, Pluie d’orage, Océan, Nuit étoilée, Lampe à lave, Traces de chaleur, Égaliseur.

## Contenu

- `effects.js` : le plan des touches et le calcul des couleurs, sans lien avec l’écran ni avec Razer.
- `index.html` : la page d’aperçu, avec un clavier simulé. `node dev/serve.mjs`, puis http://localhost:8791.
- `dev/play.mjs` : joue un effet sur le vrai clavier. `node dev/play.mjs ocean 60` pour une minute d’Océan ; `Ctrl+C` rend la main à Synapse.

## À savoir

Le SDK s’utilise par sa DLL (`RzChromaSDK64.dll`). L’interface REST de Razer répond, mais chaque image est refusée avec le code 126 (constaté avec le SDK 3.39, le 26/12/2026).
