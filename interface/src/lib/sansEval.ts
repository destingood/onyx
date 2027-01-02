import { z } from "zod";

// La page interdit `eval` : zod ne doit pas l'essayer. À importer en premier, le choix se fait à la création de chaque schéma.
z.config({ jitless: true });
