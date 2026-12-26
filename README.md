# Luminator

Des effets lumineux faits maison pour le clavier Razer Ornata Chroma (AZERTY).

**État : en chantier.** La page d’aperçu fonctionne. L’envoi au vrai clavier est encore à l’étude : avec le SDK Chroma 4.0.1, les images sont acceptées mais le clavier reste noir.

Effets prévus dans le programme : Feu de camp, Aurore boréale, Pluie d’orage, Océan, Nuit étoilée, Lampe à lave, Traces de chaleur, Égaliseur.

## Essayer l’aperçu

Avec Node.js : `node dev/serve.mjs`, puis http://localhost:8791. La page montre un clavier simulé : clique sur un effet pour le voir en grand, et tape au clavier pour essayer ceux qui réagissent à la frappe.

## Contenu

- `effects.js` : le plan des touches et le calcul des couleurs, sans lien avec l’écran ni avec Razer.
- `index.html` : la page d’aperçu.
- `dev/play.mjs` : envoie un effet au clavier par le SDK Chroma (Windows, Synapse 4). `node dev/play.mjs ocean 60` pour une minute d’Océan ; `Ctrl+C` rend la main à Synapse.

Projet personnel, sans lien avec Razer.
