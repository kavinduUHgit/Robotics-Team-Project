# Face enrolment (spec 18.5)

No training: faces are recognised with SFace embeddings (OpenCV zoo, 128-d) compared by cosine similarity (≥ 0.36).
"Remember my face, I'm Sam" runs a guided enrolment: 5 captures (straight, left, right, up, smile), averaged into one
template stored in the local memory DB (`people.face_template`). Only embeddings are stored, never face images.
Forget a face from the dashboard (Memory → forget face) or by saying "forget my face".
