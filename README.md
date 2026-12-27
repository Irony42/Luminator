# Luminator

Des effets lumineux faits maison pour le clavier Razer Ornata Chroma (AZERTY), dans un petit programme Windows posé à côté de l’horloge.

Douze effets, en deux catégories :

- **Classiques** : Feu de camp, Aurore boréale, Pluie d’orage, Océan, Nuit étoilée, Lampe à lave, Projections (des couleurs partent du centre et remplissent le clavier), Neige, Course du soleil (le ciel suit l’heure, avec le lever et le coucher du soleil en France), Encres.
- **Réactifs** : Traces de chaleur (les touches utilisées chauffent) et Égaliseur (suit le son du PC).

Luminator peut aussi changer de thème tout seul, au hasard parmi les classiques, avec un délai au choix, de 1 à 600 minutes.

![La fenêtre de Luminator : le clavier en direct éclaire toute la fenêtre avec le thème Aurore boréale, au-dessus des réglages et du ruban des douze thèmes animés](docs/fenetre.jpg)

## Utiliser

- **Clic gauche** sur l’icône : la fenêtre, avec les effets animés, la vitesse, la luminosité, l’ondulation à chaque touche, le changement de thème automatique, le minuteur et le démarrage avec Windows.
- **Clic droit** : changer de thème, activer le changement automatique, lancer un minuteur, mettre en pause (Synapse reprend le clavier) ou quitter.
- **Minuteur** : les touches F12 à F1 s’éteignent une à une par-dessus l’effet. À la fin, tout le clavier clignote en blanc pendant 10 secondes et Windows affiche une notification. En pause, il n’y a que la notification. Quitter Luminator arrête le minuteur.
- Fermer la fenêtre laisse l’effet tourner.

![Un minuteur en cours sur le thème Feu de camp : il reste 44 secondes, les touches F10 à F12 sont éteintes et F9 s’éteint](docs/minuteur.jpg)

Si Synapse éteint le clavier quand le PC est inactif, il l’éteint aussi avec Luminator. Ce délai se règle dans Synapse.

## Installer

Il faut Windows et le SDK .NET 10. `dev\publish.ps1` fabrique le programme dans `dist\Luminator` ; lance ensuite `Luminator.exe`.

## Vie privée

Rien n’est enregistré ni envoyé. Les touches ne sont écoutées que si l’effet en a besoin, et seulement pour savoir où allumer. L’égaliseur écoute ce que le PC joue, jamais le micro. Les réglages sont dans `%APPDATA%\Luminator\settings.json`.

## Comment ça marche

Les couleurs partent directement au clavier par USB. Le SDK Chroma 4.0.1 accepte les images mais laisse les touches noires. Il sert seulement à demander à Synapse de ne plus dessiner son propre effet. Rien n’est écrit dans la mémoire du clavier.

Le protocole USB a été décrit par le projet [OpenRazer](https://openrazer.github.io/) ; le code d’ici est indépendant. Le son passe par [NAudio](https://github.com/naudio/NAudio) (MIT).

## Développer

- `src/Luminator.Core` : effets, moteur, clavier, son. `src/Luminator.App` : icône et fenêtre.
- `dotnet test Luminator.slnx` : les tests, dont la comparaison des effets avec la page d’aperçu.
- `dotnet run --project tools/Luminator.Play -c Release -- ocean 60` : joue un effet sur le clavier et mesure la régularité des images.
- `node preview/serve.mjs`, puis <http://localhost:8791> : la page d’aperçu, avec un clavier simulé.

Projet personnel, sans lien avec Razer.
