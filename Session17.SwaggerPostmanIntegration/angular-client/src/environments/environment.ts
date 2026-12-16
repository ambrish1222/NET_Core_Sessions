// Slide 18: "Keep API URLs configurable per environment." One file per environment, never a URL typed into a service.
// ng build --configuration production swaps this file for environment.prod.ts (see ../README.md, "fileReplacements").
export const environment = {
  apiUrl: 'https://localhost:7191'
};
