# Scam Sense: Source-Based Question Bank (40 questions)

Forty game questions written from two published sources. Every question cites the section and printed page numbers it is based on. Six of them (B21, B22, B28, B29, B35, B36) are the game's GCash and credit card questions (GC1-GC3, CC1-CC3), now linked to the sources. GCash is named because it is the e-wallet students use; all other brands, domains and names are fictional on purpose. The game shuffles the questions, so they have no fixed room or order; they are grouped below by difficulty only. These questions are **pending expert validation** (see `ScamSense_ValidationForm.docx`).

## Sources

- Nieles, M., Dempsey, K., & Pillitteri, V. Y. (2017). *An introduction to information security* (NIST Special Publication 800-12, Rev. 1). National Institute of Standards and Technology. https://doi.org/10.6028/NIST.SP.800-12r1
- National Cybersecurity Authority. (2021). *Cybersecurity handbook* (English version). Hellenic Republic, Ministry of Digital Governance. https://cyber.gov.gr/wp-content/uploads/2025/03/Cybersecurity-Handbook-English-version-compressed.pdf

## EASY (14)

### B01
| Category | Details |
|---|---|
| Question ID | B01 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Source | NIST SP 800-12 Rev. 1, Sec. 4.1.1 Fraud and Theft (pp. 21-22) |
| Question/Scenario | Mika gets a call from someone who says he is from the school registrar. He sounds friendly and says Mika's enrollment will be cancelled unless she tells him her student portal password. **What kind of attack is this?** |
| Choices | A. A computer virus<br>B. Social engineering<br>C. Ransomware<br>D. A normal school process |
| Correct Answer | **B. Social engineering** |
| Explanation | Social engineering uses human interaction to influence someone into breaking a security rule and giving away confidential information. NIST notes that phone calls are the most basic form. No real registrar asks for your password. |
| Learning Objective | Define social engineering and recognise it in a phone call. |
| Game Feedback | "Social engineering! The caller used pressure and a fake identity, not computer code, to get the password." |
| Source Connection | Direct: applies the NIST definition of social engineering and its phone-based example. |

### B02
| Category | Details |
|---|---|
| Question ID | B02 |
| Question Type | Scam or Legitimate |
| Difficulty | Easy |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 10 Teleworking, sub-control 10.13 (pp. 43-47); Ch. 12, Figure 10 (pp. 51-52) |
| Question/Scenario | **Email from:** security@pinoybank-alerts.example<br>**Subject:** Account Verification Required<br>"Dear Customer, we detected unusual activity. Reply to this email with your username and password within 24 hours to keep your account active." |
| Choices | Scam<br>Legitimate |
| Correct Answer | **Scam** |
| Explanation | The handbook states that no organisation, such as a bank or public authority, will ever ask you to send your credentials by email. The generic greeting "Dear Customer" and the address that is not the bank's real domain are also listed warning signs. |
| Learning Objective | Recognise that real organisations never ask for passwords by email. |
| Game Feedback | "Scam! Banks never ask for your password by email. A generic greeting and a strange sender are extra red flags." |
| Source Connection | Direct: restates the handbook's rule on credential requests and two signs from Figure 10. |

### B03
| Category | Details |
|---|---|
| Question ID | B03 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 5 User Authentication, sub-control 5.2 (pp. 26-28); Ch. 10, sub-control 10.6 (pp. 43-47) |
| Question/Scenario | You are creating a password for your new school email. **Which password is the strongest?** |
| Choices | A. juan2006<br>B. Password123<br>C. Bk7#qLm9!vRt2<br>D. qwertyuiop |
| Correct Answer | **C. Bk7#qLm9!vRt2** |
| Explanation | A strong password is at least 12 characters long, has upper- and lower-case letters, a number and a special character, and has no names or dictionary words. Only option C meets all of these. The others use a name, a common word or a keyboard pattern. |
| Learning Objective | Identify the features of a strong password. |
| Game Feedback | "Strong choice! 12+ characters, mixed letters, numbers and symbols, and no names or common words." |
| Source Connection | Direct: uses the handbook's password rule (12 characters, mixed character types, no names or dictionary words). |

### B04
| Category | Details |
|---|---|
| Question ID | B04 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 12, Figure 10, sign 5 (pp. 51-52) |
| Question/Scenario | An email says "Click here to view your updated class schedule." The button text says **portal.yourschool.edu.example**. **What should you do before clicking it?** |
| Choices | A. Click it, because the text shows the school website<br>B. Hover over (or long-press) the link to see where it really goes<br>C. Forward it to all classmates first<br>D. Reply and ask the sender if it is safe |
| Correct Answer | **B. Hover over (or long-press) the link to see where it really goes** |
| Explanation | The text of a link can say anything. Hovering the mouse over it (or long-pressing on a phone) shows the real address. If it points somewhere different from what it claims, it is a warning sign of phishing. |
| Learning Objective | Check the real destination of a link before clicking. |
| Game Feedback | "Good habit! The words on a link can lie. Hover first to see the real address." |
| Source Connection | Direct: applies Figure 10, sign 5 (a hovered link pointing to a different URL). |

### B05
| Category | Details |
|---|---|
| Question ID | B05 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 10 Teleworking, sub-control 10.12 (pp. 43-47) |
| Question/Scenario | You are about to type your card number on an online shop's checkout page. **What should the web address show, at minimum?** |
| Choices | A. It starts with https:// and shows a padlock icon<br>B. It has many colourful ads<br>C. It starts with http:// only<br>D. Nothing; the address does not matter |
| Correct Answer | **A. It starts with https:// and shows a padlock icon** |
| Explanation | The handbook advises sending personal information only to pages that use https, shown by "https://" and a padlock. This means the connection is encrypted. It is a minimum check only: a scam shop can also have a padlock, so you still need to check the seller. |
| Learning Objective | Check for a secure connection before entering personal or card details. |
| Game Feedback | "Right! https and a padlock mean the connection is encrypted. It does not prove the shop is honest, so check the seller too." |
| Source Connection | Application: uses the handbook's https check; the explanation adds that a padlock alone does not prove a site is genuine. |

### B06
| Category | Details |
|---|---|
| Question ID | B06 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Source | NIST SP 800-12 Rev. 1, Sec. 1.4 Important Terminology (pp. 2-3); Cybersecurity Handbook (Greece NCSA), Ch. 17 Incident Handling (pp. 63-65) |
| Question/Scenario | Ransomware infects the school library computer. All the e-book files are locked, and nobody can open them until a ransom is paid. **Which security goal was mainly broken?** |
| Choices | A. Confidentiality<br>B. Integrity<br>C. Availability<br>D. None of them |
| Correct Answer | **C. Availability** |
| Explanation | NIST defines availability as ensuring timely and reliable access to and use of information. The files still exist but cannot be used, so availability is lost. The handbook gives ransomware as an example of an incident where availability is lost. |
| Learning Objective | Connect ransomware to the loss of availability in the CIA triad. |
| Game Feedback | "Availability! The files weren't stolen or changed; nobody could use them." |
| Source Connection | Direct: applies the NIST definition of availability and the handbook's ransomware example. |

### B07
| Category | Details |
|---|---|
| Question ID | B07 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Source | NIST SP 800-12 Rev. 1, Sec. 10.7 Identification and Authentication (pp. 62-63); Cybersecurity Handbook (Greece NCSA), Ch. 5 User Authentication (pp. 26-28) |
| Question/Scenario | To log in to your e-wallet, you must type your password **and** enter a code from an app on your phone. **Why is this safer than a password alone?** |
| Choices | A. It makes the password shorter<br>B. It needs two different kinds of proof: something you know and something you have<br>C. It lets anyone log in faster<br>D. It stops all scams forever |
| Correct Answer | **B. It needs two different kinds of proof: something you know and something you have** |
| Explanation | NIST lists ways to prove identity, including something you know (a password or PIN) and something you have (a token, such as a phone). Using two of them means a stolen password alone is not enough. It lowers the risk but does not stop every scam. |
| Learning Objective | Explain why two-factor authentication is stronger than a password alone. |
| Game Feedback | "Correct! A thief would need your password AND your phone." |
| Source Connection | Direct: applies NIST's authentication factors and the handbook's two-factor authentication guidance. |

### B21
| Category | Details |
|---|---|
| Question ID | B21 |
| Game Question | GC1 |
| Question Type | Scam or Legitimate |
| Difficulty | Easy |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 10 Teleworking, sub-control 10.13 (pp. 43-47); NIST SP 800-12 Rev. 1, Sec. 4.1.1 Fraud and Theft, Social Engineering (pp. 21-22) |
| Question/Scenario | **Context:** You use GCash every week. You finished its ID verification in the app last year.<br>**SMS from:** +63 966 214 7730 (not in your contacts)<br>"GCash: Your account is TEMPORARILY RESTRICTED due to incomplete verification. Verify within 24 hours to avoid permanent deactivation: gcash-verify-account.example/kyc" |
| Choices | Scam<br>Legitimate |
| Correct Answer | **Scam** |
| Explanation | GCash does not send links by text to "verify" an account. A random mobile number, a 24-hour threat and a look-alike link are the signs. The handbook advises not clicking links in a suspicious message, because the link may lead to a fake site that asks for your credentials, and checking the sender through another channel. Open the GCash app yourself, and never type your MPIN or OTP on a web page. |
| Learning Objective | Spot a fake e-wallet text that uses a threat and a look-alike link. |
| Game Feedback | "Scam! A random number + a deadline + a link = a fake GCash text. Check inside the app." |
| Source Connection | Application: applies the handbook's rules for suspicious messages (10.13) and NIST's description of social engineering to a text message (smishing). Game question GC1. |

### B22
| Category | Details |
|---|---|
| Question ID | B22 |
| Game Question | CC1 |
| Question Type | Scam or Legitimate |
| Difficulty | Easy |
| Source | NIST SP 800-12 Rev. 1, Sec. 4.1.1 Fraud and Theft, Social Engineering (pp. 21-22); Cybersecurity Handbook (Greece NCSA), Ch. 10 Teleworking, sub-control 10.13 (pp. 43-47) |
| Question/Scenario | **Context:** Your parent gave you a supplementary credit card ending 4821. You have not used it this week.<br>**SMS from:** +63 917 830 5521 (not in your contacts)<br>"[CARD ALERT] Your credit card ending 4821 was charged PHP 18,450.00 at ONLINESHOP-PH. If this was NOT you, cancel within 30 minutes: card-dispute-ph.example/cancel" |
| Choices | Scam<br>Legitimate |
| Correct Answer | **Scam** |
| Explanation | A big, scary charge makes you panic and tap the link. Real card alerts come from the bank's official sender, and to dispute a charge you call the number printed on the back of your card, not a link from a random number. The handbook advises verifying the sender (for example, by phone) instead of using the link. The fake page would ask for your card number, CVV and OTP. |
| Learning Objective | Handle a worrying card alert by contacting the bank through a number you trust. |
| Game Feedback | "Scam! Panic + a 30-minute deadline + a link. Call the number on the back of the card instead." |
| Source Connection | Application: applies NIST's social engineering description and the handbook's "verify the sender" rule to a credit card alert. Game question CC1. |

### B23
| Category | Details |
|---|---|
| Question ID | B23 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Source | NIST SP 800-12 Rev. 1, Appendix B Glossary, entry "Phishing"; Sec. 4.1.1 Fraud and Theft, Social Engineering (pp. 21-22) |
| Question/Scenario | You click a link in an email that says it is from PinoyBank. The page looks exactly like the bank's website and asks you to "confirm" your credit card number, expiry date and CVV. **What is this called?** |
| Choices | A. Phishing<br>B. A software update<br>C. A data backup<br>D. Two-factor authentication |
| Correct Answer | **A. Phishing** |
| Explanation | NIST defines phishing as an attempt to get sensitive data, such as bank account numbers, through a fraudulent request in an email or on a website, where the attacker pretends to be a real business or a trusted person. A look-alike bank page that asks for card details is a typical example. |
| Learning Objective | Define phishing and recognise it when card details are requested. |
| Game Feedback | "Phishing! A fake bank page wants your card details. Go to the bank's site or app yourself." |
| Source Connection | Direct: applies the NIST glossary definition of phishing. |

### B24
| Category | Details |
|---|---|
| Question ID | B24 |
| Question Type | Scam or Legitimate |
| Difficulty | Easy |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 10 Teleworking, sub-control 10.13 (pp. 43-47); NIST SP 800-12 Rev. 1, Sec. 4.1.1 Fraud and Theft, Social Media (pp. 21-22) |
| Question/Scenario | **Facebook page:** "MegaDeals PH" (created 5 days ago)<br>"FLASH SALE! Brand-new smartphones for only PHP 2,999 (95% off)! TODAY ONLY. Pay by GCash or bank transfer to reserve. No cash on delivery." |
| Choices | Scam<br>Legitimate |
| Correct Answer | **Scam** |
| Explanation | The handbook warns against messages with strange claims and offers that are "too good to be true". A new page, a huge discount, a one-day deadline and payment only by transfer (which is hard to get back) are classic signs of a fake online seller. NIST notes that criminals use easily made, unverified social media accounts to deceive people. |
| Learning Objective | Recognise a too-good-to-be-true online selling scam. |
| Game Feedback | "Scam! 95% off, today only, transfer only, from a 5-day-old page. If it's too good to be true, it is." |
| Source Connection | Direct: applies the handbook's "too good to be true" rule and NIST's point on fake social media accounts. |

### B25
| Category | Details |
|---|---|
| Question ID | B25 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Source | NIST SP 800-12 Rev. 1, Sec. 1.4 Important Terminology (pp. 2-3) |
| Question/Scenario | While you pay at a store, someone behind you takes a photo of your credit card, including the card number and the 3-digit CVV on the back. **Which security goal was broken?** |
| Choices | A. Confidentiality<br>B. Integrity<br>C. Availability<br>D. None of them |
| Correct Answer | **A. Confidentiality** |
| Explanation | NIST defines confidentiality as keeping authorised limits on who can see and share information. Your card details were not changed (integrity) and you can still use the card (availability), but someone who should not see them now has them. Call your bank to block the card. |
| Learning Objective | Connect the exposure of card details to the loss of confidentiality. |
| Game Feedback | "Confidentiality! Your card details were seen by someone who shouldn't have them." |
| Source Connection | Direct: applies the NIST definition of confidentiality. |

### B26
| Category | Details |
|---|---|
| Question ID | B26 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 10 Teleworking, sub-control 10.9 (pp. 43-47); Ch. 7 Malware Protection (pp. 34-36) |
| Question/Scenario | Your phone has your GCash and banking apps. **Which "update" notice is safe to follow?** |
| Choices | A. A website pop-up: "Your phone has 3 viruses! Download CleanerPro.apk now"<br>B. A system update shown in your phone's own Settings app<br>C. A text with a link to "update your banking app"<br>D. A file sent by a stranger on Messenger called Update.apk |
| Correct Answer | **B. A system update shown in your phone's own Settings app** |
| Explanation | The handbook advises using up-to-date, supported software and turning on automatic updates. It also warns that malware spreads through malicious websites and careless software installs. Real updates come from the phone's settings or the official app store, not from pop-ups, texts or strangers. |
| Learning Objective | Tell a real software update from a fake one that installs malware. |
| Game Feedback | "Right! Update through your phone's settings or the official app store only." |
| Source Connection | Application: combines the handbook's update rule (10.9) with its malware infection routes. |

### B27
| Category | Details |
|---|---|
| Question ID | B27 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 10 Teleworking, sub-control 10.12 (pp. 43-47); NIST SP 800-12 Rev. 1, Sec. 4.2.3 Impacts to Personal Privacy of Information Sharing (p. 25) |
| Question/Scenario | You just got your first credit card and want to post about it. **Which is the safest choice?** |
| Choices | A. Post a photo of the front and back of the card<br>B. Post a photo of the front showing the full number and expiry date<br>C. Do not post the card, or cover the number, name, expiry date and CVV completely<br>D. Post a screenshot of the OTP you received when you activated it |
| Correct Answer | **C. Do not post the card, or cover the number, name, expiry date and CVV completely** |
| Explanation | The handbook advises paying special attention to what you post on social networks. NIST warns that personal information people share voluntarily can be used for social engineering or to get past security checks. Card details in a photo are enough for online purchases. |
| Learning Objective | Avoid oversharing financial details on social media. |
| Game Feedback | "Safe choice! A card photo can be used to shop online. Keep it off social media." |
| Source Connection | Application: applies the handbook's social media rule (10.12) and NIST's oversharing warning to a credit card. |

## MEDIUM (14)

### B08
| Category | Details |
|---|---|
| Question ID | B08 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 6 Network Security (pp. 29-33); Ch. 10, sub-control 10.14 (pp. 43-47) |
| Question/Scenario | At a mall, you see two Wi-Fi networks with the same name, **MallCity_FreeWiFi**. One has a much stronger signal. You want to check your online banking. **What is the safest choice?** |
| Choices | A. Connect to the stronger one and log in quickly<br>B. Connect to either one; free Wi-Fi is always safe<br>C. Use your own mobile data or personal hotspot for banking<br>D. Ask a stranger which one is real |
| Correct Answer | **C. Use your own mobile data or personal hotspot for banking** |
| Explanation | This may be an "evil twin": a fake access point that copies the real network's name with a stronger signal to steal passwords. The handbook advises avoiding public Wi-Fi for sensitive accounts such as banking and using your own mobile network instead. |
| Learning Objective | Recognise an evil-twin Wi-Fi and choose a safe connection for sensitive logins. |
| Game Feedback | "Safe choice! Two networks with the same name can mean an evil twin. Use your own data for banking." |
| Source Connection | Direct: applies the handbook's evil-twin description and its public Wi-Fi advice. |

### B09
| Category | Details |
|---|---|
| Question ID | B09 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Source | NIST SP 800-12 Rev. 1, Sec. 4.2.3 Impacts to Personal Privacy of Information Sharing (p. 25) |
| Question/Scenario | A viral post says: "Find your K-drama name! Comment your birth month, your first pet's name and your mother's maiden name." **Why is joining this risky?** |
| Choices | A. It is not risky; it is only a game<br>B. These answers are often used as security questions, so attackers can use them to get into your accounts<br>C. It will make your phone slow<br>D. Only the post's owner can see your comment |
| Correct Answer | **B. These answers are often used as security questions, so attackers can use them to get into your accounts** |
| Explanation | NIST warns that personal information people share voluntarily on social media can be used for social engineering or to bypass common authentication measures. Pet names and maiden names are common security-question answers. |
| Learning Objective | Recognise how oversharing on social media helps attackers. |
| Game Feedback | "Exactly! Those 'fun' answers are the same ones used to reset your passwords." |
| Source Connection | Direct: applies NIST's warning about shared personal information being used to bypass authentication. |

### B10
| Category | Details |
|---|---|
| Question ID | B10 |
| Question Type | Scam or Legitimate |
| Difficulty | Medium |
| Source | NIST SP 800-12 Rev. 1, Sec. 4.1.1 Fraud and Theft, Social Media (pp. 21-22) |
| Question/Scenario | **Messenger, from "Carlo Reyes" (account created 2 days ago, same profile photo as your classmate Carlo):** "Uy! Here are our photos from the field trip. Log in with your Facebook to view: fb-photos-share.example/album" |
| Choices | Scam<br>Legitimate |
| Correct Answer | **Scam** |
| Explanation | NIST explains that criminals create fake, unverified social media accounts to impersonate trusted people and send malicious links. A brand-new account copying a friend's photo, plus a link asking you to log in again, are strong signs of impersonation. |
| Learning Objective | Spot an impersonation account on social media. |
| Game Feedback | "Scam! A two-day-old copy of your friend's account is asking you to log in. Message the real Carlo another way to check." |
| Source Connection | Direct: applies NIST's description of fake social media accounts that impersonate trusted people. |

### B11
| Category | Details |
|---|---|
| Question ID | B11 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 7 Malware Protection (pp. 34-36); Ch. 10, sub-control 10.13 (pp. 43-47) |
| Question/Scenario | You receive an email with an attachment, **Grades_Update.docm**. When opened, a yellow bar says "Click Enable Content to view your grades." **What should you do?** |
| Choices | A. Click Enable Content, because it is about grades<br>B. Do not enable content; check with the sender through another channel first<br>C. Forward it to classmates so they can see their grades too<br>D. Disable your antivirus so the file can open |
| Correct Answer | **B. Do not enable content; check with the sender through another channel first** |
| Explanation | The handbook describes malware such as Emotet that usually starts when a victim opens a malicious Word document sent by email. Enabling content lets hidden code run. It advises not to open suspicious attachments and to verify the sender, for example by phone. |
| Learning Objective | Recognise a malicious document attachment and respond safely. |
| Game Feedback | "Smart! 'Enable Content' on an unexpected file is how many infections start. Verify first." |
| Source Connection | Direct: applies the handbook's Emotet example and its rules for suspicious emails. |

### B12
| Category | Details |
|---|---|
| Question ID | B12 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Source | NIST SP 800-12 Rev. 1, Sec. 4.1.4 Malicious Code (pp. 23-24) |
| Question/Scenario | Leo downloads a free photo-editing app from an unofficial website. It edits photos well, but it also secretly sends his contact list to strangers. **What type of malware is this?** |
| Choices | A. Worm<br>B. Trojan horse<br>C. Logic bomb<br>D. Ransomware |
| Correct Answer | **B. Trojan horse** |
| Explanation | NIST defines a Trojan horse as a program that performs a desired task but also includes unexpected and undesirable functions. The app works as an editor while it secretly steals data. |
| Learning Objective | Identify a Trojan horse from its behaviour. |
| Game Feedback | "Trojan horse! It looks useful on the outside but hides something harmful inside." |
| Source Connection | Direct: applies the NIST definition of a Trojan horse. |

### B13
| Category | Details |
|---|---|
| Question ID | B13 |
| Question Type | Scam or Legitimate |
| Difficulty | Medium |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 10 Teleworking, sub-control 10.13 (pp. 43-47) |
| Question/Scenario | **Email from:** itservices@yourschool.edu.example (the address your school always uses)<br>"The student portal will be under maintenance on Saturday, 8:00-10:00 AM. You do not need to do anything. Reminder: IT Services will never ask for your password. To log in, type the portal address yourself in your browser." |
| Choices | Scam<br>Legitimate |
| Correct Answer | **Legitimate** |
| Explanation | The message comes from the school's usual address, asks for nothing sensitive, has no link or attachment, and tells you to type the address yourself. This matches the handbook's advice: real organisations do not ask for credentials, and you should reach sites on your own rather than through email links. |
| Learning Objective | Recognise the signs of a genuine notice, not only the signs of a scam. |
| Game Feedback | "Legitimate! Known sender, no link, no request for your password. That is what a real notice looks like." |
| Source Connection | Application: builds a genuine message from the handbook's guidance so players also learn what legitimate looks like. |

### B14
| Category | Details |
|---|---|
| Question ID | B14 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 5 User Authentication (pp. 26-28); Ch. 10, sub-control 10.6 (pp. 43-47) |
| Question/Scenario | Your account lets you choose how to receive login codes. **Which option does the handbook consider more secure?** |
| Choices | A. A code sent by SMS text message<br>B. A code generated by an authenticator app on your own phone<br>C. No code, just a longer password<br>D. The same code every time |
| Correct Answer | **B. A code generated by an authenticator app on your own phone** |
| Explanation | The handbook says SMS codes are more vulnerable, especially to SIM swapping, where a criminal takes over your phone number. An authenticator app creates the code on your device, so it is not sent over an insecure network. SMS codes are still better than no second factor. |
| Learning Objective | Compare SMS codes and authenticator apps as second factors. |
| Game Feedback | "Right! App codes stay on your phone. SMS codes can be stolen by SIM swapping." |
| Source Connection | Direct: applies the handbook's comparison of SMS and authenticator-app codes. |

### B28
| Category | Details |
|---|---|
| Question ID | B28 |
| Game Question | CC2 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Source | NIST SP 800-12 Rev. 1, Sec. 4.1.1 Fraud and Theft, Social Engineering (pp. 21-22) and Sec. 10.7 Identification and Authentication (pp. 62-63); Cybersecurity Handbook (Greece NCSA), Ch. 12, sub-control 12.2 (pp. 51-52) |
| Question/Scenario | **A phone call:** "Good afternoon, this is the Fraud Department of your bank. We see a suspicious PHP 25,000 purchase on your card ending 4821. To block it, please read me the 6-digit OTP we just sent to your phone." The caller already knows your full name. **What should you do?** |
| Choices | A. Read the OTP so they can block the purchase<br>B. Hang up and call the number printed on the back of your card<br>C. Give your card's CVV instead of the OTP<br>D. Ask them to email you the request first |
| Correct Answer | **B. Hang up and call the number printed on the back of your card** |
| Explanation | NIST notes that phone calls are the most basic form of social engineering, and the handbook lists impersonated phone calls among the attacks people should learn to spot. An OTP is a one-time key: whoever has it can approve a payment, not block one. Real bank staff never ask for your OTP, PIN or CVV, and knowing your name proves nothing. |
| Learning Objective | Never share an OTP, PIN or CVV, even with someone who says they are from your bank. |
| Game Feedback | "Hang up! No real bank asks for your OTP. Call the number on the back of your card." |
| Source Connection | Application: applies NIST's phone-based social engineering and authentication factors, and the handbook's impersonated-call example. Game question CC2. |

### B29
| Category | Details |
|---|---|
| Question ID | B29 |
| Game Question | GC2 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Source | NIST SP 800-12 Rev. 1, Sec. 4.1.1 Fraud and Theft, Social Engineering (pp. 21-22); Cybersecurity Handbook (Greece NCSA), Ch. 10 Teleworking, sub-control 10.13 (pp. 43-47) |
| Question/Scenario | **A text from an unknown number:** "You have received PHP 2,500.00 from J. DELA CRUZ. Ref No. 7012 3345." A minute later: "Hala sorry po, napadala ko sa maling number! Pakibalik po sa 0917 555 0123, pambayad ko po sa ospital." (In English: "Oh no, sorry, I sent it to the wrong number! Please send it back to 0917 555 0123, it's for my hospital bill.") **What should you do first?** |
| Choices | A. Send PHP 2,500 back to the number in the text right away<br>B. Open the GCash app and check your real transaction history before doing anything<br>C. Keep the money and block the number<br>D. Send back half of it to be fair |
| Correct Answer | **B. Open the GCash app and check your real transaction history before doing anything** |
| Explanation | The "You have received" text came from an ordinary mobile number, so it can be fake. Check your real balance and history inside the GCash app. If nothing arrived, it is a scam: send nothing and report the number. If money really did arrive by mistake, let GCash reverse it through the app's Help Center. This follows the handbook's advice to verify a message through another channel before acting. |
| Learning Objective | Check e-wallet notifications inside the official app before sending money. |
| Game Feedback | "Check first! Your real history in the app shows whether any money arrived." |
| Source Connection | Application: applies NIST's social engineering description (pressure and a sad story) and the handbook's "verify first" rule. Game question GC2. |

### B30
| Category | Details |
|---|---|
| Question ID | B30 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Source | NIST SP 800-12 Rev. 1, Sec. 4.1.1 Fraud and Theft, Social Media (pp. 21-22) |
| Question/Scenario | You post a complaint on PinoyBank's Facebook page about a double charge on your credit card. Minutes later, a page called "PinoyBank Support Team" (created last week, 120 followers) messages you: "We can refund you now. Send your card number, expiry date and the OTP we will send." **What is happening?** |
| Choices | A. The bank's real support team is helping you<br>B. A fake account is pretending to be customer service to steal your card details<br>C. The bank's system made an error<br>D. It is a free refund promo |
| Correct Answer | **B. A fake account is pretending to be customer service to steal your card details** |
| Explanation | NIST explains that criminals use easily made, fake and unverified social media accounts to impersonate customer service representatives and other trusted people. Public complaints show scammers who to target. A new page with few followers that asks for card details and an OTP is not the bank. |
| Learning Objective | Recognise fake customer service accounts on social media. |
| Game Feedback | "Fake support! Real banks never ask for your OTP in a chat. Use the bank's official hotline." |
| Source Connection | Direct: applies NIST's example of fake accounts impersonating customer service representatives. |

### B31
| Category | Details |
|---|---|
| Question ID | B31 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 5 User Authentication (pp. 26-28); Ch. 10, sub-control 10.6 (pp. 43-47) |
| Question/Scenario | Your phone suddenly shows "No SIM" for several hours, although you paid your bill. That night you get an email saying your e-wallet MPIN was changed. **What is most likely happening?** |
| Choices | A. Normal network maintenance<br>B. SIM swapping: a criminal took over your number to receive your SMS codes<br>C. Your phone needs a software update<br>D. Your prepaid load expired |
| Correct Answer | **B. SIM swapping: a criminal took over your number to receive your SMS codes** |
| Explanation | The handbook says codes sent by SMS are more vulnerable, especially to SIM swapping, where a criminal takes over your phone number. With your number, they receive the OTPs needed to reset your e-wallet. Call your mobile network and your e-wallet provider at once, and use an authenticator app where it is offered. |
| Learning Objective | Recognise the signs of a SIM swap attack on an e-wallet. |
| Game Feedback | "SIM swap! Losing signal and then an MPIN change is a red alert. Call your network and e-wallet right away." |
| Source Connection | Direct: applies the handbook's warning about SIM swapping and SMS codes. |

### B32
| Category | Details |
|---|---|
| Question ID | B32 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 9 Web Application Security (pp. 39-42); Ch. 10, sub-control 10.12 (pp. 43-47) |
| Question/Scenario | An online shop's checkout page starts with https:// and shows a padlock. It asks for your card number, expiry date and CVV, **and also** your card's ATM PIN and your online banking password. **What is the red flag?** |
| Choices | A. There is no red flag, because the page has a padlock<br>B. A shop never needs your ATM PIN or banking password; the padlock does not prove the shop is honest<br>C. Asking for the expiry date is the red flag<br>D. The page should use http:// instead |
| Correct Answer | **B. A shop never needs your ATM PIN or banking password; the padlock does not prove the shop is honest** |
| Explanation | The handbook lists the theft of credentials and credit card numbers as a main goal of attacks on web shops and banking sites. It says https and a padlock mean the connection is secure and the site has a valid certificate, which is only a minimum check. A checkout never needs your PIN or banking password. |
| Learning Objective | Spot a fake checkout page that asks for more than a payment needs. |
| Game Feedback | "Red flag! A padlock only protects the connection. No shop needs your PIN or banking password." |
| Source Connection | Application: applies the handbook's web application risks (Ch. 9) and its https check (10.12) to an online checkout. |

### B33
| Category | Details |
|---|---|
| Question ID | B33 |
| Question Type | Scam or Legitimate |
| Difficulty | Medium |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 10 Teleworking, sub-control 10.13 (pp. 43-47); Ch. 12, Figure 10 (pp. 51-52) |
| Question/Scenario | **Context:** One minute ago, you paid your classmate PHP 350 for a class shirt using the GCash app.<br>**SMS from:** GCash<br>"You have sent PHP 350.00 to M. SANTOS on 12-03-2026 10:42 AM. Ref. No. 9021 5567 8812. If you did not make this transaction, open the GCash app and go to Help." |
| Choices | Scam<br>Legitimate |
| Correct Answer | **Legitimate** |
| Explanation | The message matches what you just did (same amount, same time), has no link, asks for nothing, and tells you to use the app if something is wrong. A sender name alone can be faked, so the strongest proof is that it matches a payment you really made and that you can confirm it in the app's history. This is the opposite of the warning signs in the handbook. |
| Learning Objective | Recognise a genuine transaction receipt, not only the signs of a scam. |
| Game Feedback | "Legitimate! It matches your payment, has no link and asks for nothing." |
| Source Connection | Application: builds a genuine message from the handbook's guidance so players also learn what legitimate looks like. |

### B34
| Category | Details |
|---|---|
| Question ID | B34 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Source | NIST SP 800-12 Rev. 1, Sec. 1.4 Important Terminology (pp. 2-3) and Sec. 10.20 System and Information Integrity (p. 70) |
| Question/Scenario | Your student org treasurer receives a supplier's invoice by email. An attacker secretly changed the bank account number in the invoice before it arrived, so the org's payment goes to the attacker. **Which security goal was mainly broken?** |
| Choices | A. Confidentiality<br>B. Integrity<br>C. Availability<br>D. Authentication of the treasurer |
| Correct Answer | **B. Integrity** |
| Explanation | NIST defines integrity as guarding against improper changes to or destruction of information. The invoice was not just seen by the attacker; it was altered. Before paying, the treasurer should confirm any account number with the supplier through a number already known. |
| Learning Objective | Connect a changed payment detail to the loss of integrity. |
| Game Feedback | "Integrity! The invoice was changed. Always confirm new account numbers by phone." |
| Source Connection | Direct: applies the NIST definition of integrity. |

## HARD (12)

### B15
| Category | Details |
|---|---|
| Question ID | B15 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Source | NIST SP 800-12 Rev. 1, Sec. 4.1.4 Malicious Code, Ransomware (pp. 23-24); Cybersecurity Handbook (Greece NCSA), Ch. 10, sub-control 10.11 (pp. 43-47); Ch. 16 Data Backups (pp. 61-62) |
| Question/Scenario | Your laptop shows: "Your files are encrypted. Pay PHP 5,000 in crypto within 48 hours to get them back." You have a backup on an external drive that was unplugged. **What is the best response?** |
| Choices | A. Pay right away, because paying always returns the files<br>B. Disconnect the laptop, report it to IT or an adult, and restore your files from the unplugged backup after the laptop is cleaned<br>C. Plug in the backup drive now to copy more files<br>D. Ignore it and keep using the laptop |
| Correct Answer | **B. Disconnect the laptop, report it to IT or an adult, and restore your files from the unplugged backup after the laptop is cleaned** |
| Explanation | NIST warns that even if you pay, there is no guarantee the attacker will unlock your files. The handbook advises regular backups on external storage that is disconnected when not in use, so ransomware cannot reach them. Plugging the backup into an infected laptop could lock it too. |
| Learning Objective | Choose a safe response to ransomware and explain why offline backups matter. |
| Game Feedback | "Best move! Paying is no guarantee. A backup kept unplugged is what saves your files." |
| Source Connection | Direct: combines NIST's ransomware warning with the handbook's backup advice. |

### B16
| Category | Details |
|---|---|
| Question ID | B16 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 4 Access Control (pp. 23-25); Ch. 10, sub-control 10.8 (pp. 43-47); NIST SP 800-12 Rev. 1, Sec. 10.1 Access Control (p. 59) |
| Question/Scenario | Ana uses an **administrator** account on her laptop for everything, including browsing and opening email. **Why is it safer to use a normal (non-admin) account for daily use?** |
| Choices | A. Normal accounts make the internet faster<br>B. If malware gets in, it only gets the limited rights of a normal account, so it causes less damage<br>C. Admin accounts cannot open email<br>D. There is no difference |
| Correct Answer | **B. If malware gets in, it only gets the limited rights of a normal account, so it causes less damage** |
| Explanation | The handbook explains that when a user with unnecessary administrator rights opens a malicious attachment, the malware runs with administrator permissions and can take full control. This is the principle of least privilege, which NIST lists as an access-control measure: use only the access you need. |
| Learning Objective | Explain least privilege and how it limits malware damage. |
| Game Feedback | "Correct! Less power for your daily account means less power for any malware that sneaks in." |
| Source Connection | Application: applies the handbook's admin-rights example and NIST's least-privilege control to a personal laptop. |

### B17
| Category | Details |
|---|---|
| Question ID | B17 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 5 User Authentication (pp. 26-28); Ch. 10, sub-control 10.6 (pp. 43-47) |
| Question/Scenario | An online game Paolo plays was hacked, and its user passwords were leaked. Paolo uses the **same password** for the game and his school email. **What is the main risk, and what should he do?** |
| Choices | A. No risk, because only the game was hacked<br>B. Attackers can try the leaked password on his other accounts; he should change it everywhere, use a different password for each account and turn on two-factor authentication<br>C. He should delete the game only<br>D. He should post a warning on social media and keep the password |
| Correct Answer | **B. Attackers can try the leaked password on his other accounts; he should change it everywhere, use a different password for each account and turn on two-factor authentication** |
| Explanation | The handbook lists stealing a password from a personal account that is also used for another account as a common way credentials are compromised. It advises a different password for each account and two-factor authentication where supported. |
| Learning Objective | Explain the danger of reusing passwords and the steps to reduce it. |
| Game Feedback | "Exactly! One leaked password can open every account that shares it. Make each one unique." |
| Source Connection | Direct: applies the handbook's password-reuse risk and its unique-password and 2FA advice. |

### B18
| Category | Details |
|---|---|
| Question ID | B18 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Source | NIST SP 800-12 Rev. 1, Sec. 4.1.1 Fraud and Theft (pp. 21-22) and 4.1.2 Insider Threat (p. 22); Cybersecurity Handbook (Greece NCSA), Ch. 2 Secure Configuration, sub-control 2.11 (pp. 17-19) |
| Question/Scenario | Jenny left the student council three months ago, but she can still log in to the council's shared drive. Yesterday, important files there were deleted using her account. **Which security practice failed?** |
| Choices | A. Using antivirus software<br>B. Removing access promptly when someone leaves<br>C. Using https<br>D. Backing up the phone |
| Correct Answer | **B. Removing access promptly when someone leaves** |
| Explanation | NIST notes that former members are a threat because they know how things work, especially if their access is not removed promptly. The handbook advises disabling accounts that are no longer linked to a user or no longer needed. Even if someone else misused her account, the open account was the weakness. |
| Learning Objective | Recognise the insider risk of accounts that are not removed. |
| Game Feedback | "Right! Old accounts should be closed as soon as someone leaves. Open doors invite trouble." |
| Source Connection | Direct: applies NIST's point on former members and the handbook's account-removal control. |

### B19
| Category | Details |
|---|---|
| Question ID | B19 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Source | NIST SP 800-12 Rev. 1, Sec. 10.9 Incident Response (p. 64); Cybersecurity Handbook (Greece NCSA), Ch. 17 Incident Handling (pp. 63-65) |
| Question/Scenario | You realise you clicked a phishing link and typed your school portal password on a fake page 10 minutes ago. **What should you do first?** |
| Choices | A. Do nothing and hope nobody uses it<br>B. Change your password right away and report it to the school IT office<br>C. Wait a week to see if anything happens<br>D. Delete the email so nobody finds out |
| Correct Answer | **B. Change your password right away and report it to the school IT office** |
| Explanation | Acting quickly limits the damage: changing the password stops the attacker from using it, and reporting lets IT check for misuse and warn others. NIST lists incident reporting and handling as key controls, and the handbook includes password changes among the steps after an incident. |
| Learning Objective | Respond quickly and correctly after falling for a phishing page. |
| Game Feedback | "Good call! Change it fast and report it. Hiding a mistake only helps the scammer." |
| Source Connection | Application: applies the incident reporting and handling steps in both sources to an individual student. |

### B20
| Category | Details |
|---|---|
| Question ID | B20 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 12, Figure 10, Example of phishing email detection (pp. 51-52) |
| Question/Scenario | You are checking a suspicious email using the handbook's phishing signs. **Which of these is NOT a warning sign of phishing?** |
| Choices | A. The sender's email address does not match the name in the signature<br>B. The greeting is general, such as "Dear Student"<br>C. Hovering over the link shows a different address from the one the text claims<br>D. It comes from your school's usual address, asks for nothing sensitive and has no link or attachment |
| Correct Answer | **D. It comes from your school's usual address, asks for nothing sensitive and has no link or attachment** |
| Explanation | Options A, B and C are signs listed in Figure 10: a sender address that does not match the signature, a general greeting, and a link that points somewhere else. Option D describes a normal message. Players must tell real warning signs from normal features. |
| Learning Objective | Apply several phishing warning signs at once to judge an email. |
| Game Feedback | "Correct! A, B and C are red flags. D is what a normal message looks like." |
| Source Connection | Direct: uses the warning signs in the handbook's Figure 10. |

### B35
| Category | Details |
|---|---|
| Question ID | B35 |
| Game Question | CC3 |
| Question Type | Scam or Legitimate |
| Difficulty | Hard |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 10 Teleworking, sub-control 10.13 (pp. 43-47); Ch. 12, Figure 10 (pp. 51-52) |
| Question/Scenario | **Context:** Your bank's real domain is yourbank.example. Statements usually arrive in the second week of the month, and PHP 3,215.40 matches what you spent.<br>**Email from:** Card Services, statements@cards.yourbank.example<br>**Subject:** Your November credit card statement is ready<br>"Good day! Your statement for the card ending 4821 is ready. Total amount due: PHP 3,215.40, due on December 20. To view it, open your bank's app or type the bank's web address yourself. We will never ask for your PIN, OTP or CVV by email, text or phone." |
| Choices | Scam<br>Legitimate |
| Correct Answer | **Legitimate** |
| Explanation | It comes from the bank's own domain, the amount matches your spending, it has no link or attachment, and it asks for nothing. It even tells you to open the app yourself. None of the handbook's phishing signs appear. Real messages give information; scams demand action. |
| Learning Objective | Recognise a genuine bank message: right domain, expected details, no link and no request. |
| Game Feedback | "Legitimate! Real domain, expected amount, no link and no request." |
| Source Connection | Application: checks a genuine message against the handbook's Figure 10 signs. Game question CC3. |

### B36
| Category | Details |
|---|---|
| Question ID | B36 |
| Game Question | GC3 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Source | NIST SP 800-12 Rev. 1, Sec. 10.9 Incident Response (p. 64); Cybersecurity Handbook (Greece NCSA), Ch. 17 Incident Handling, sub-controls 17.2 and 17.7 (pp. 63-65) |
| Question/Scenario | You open GCash and see **PHP 4,800 sent to a number you don't know**, one hour ago. You did not send it. Earlier today you typed your MPIN on a "GCash rewards" page you found on social media. **What should you do first?** |
| Choices | A. Report it right away through the GCash app's Help Center and change your MPIN<br>B. Post the unknown number on Facebook to warn others<br>C. Text the unknown number and ask for your money back<br>D. Wait a day to see if the money comes back |
| Correct Answer | **A. Report it right away through the GCash app's Help Center and change your MPIN** |
| Explanation | Act fast through official channels: report the unauthorised transfer in the GCash app's Help Center (or the official hotline) so they can try to stop the money, and change your MPIN because it was stolen. Keep screenshots as evidence and report to the PNP Anti-Cybercrime Group or the NBI. The handbook's incident steps include collecting evidence, reporting to the authorities and changing passwords; NIST stresses quick response because incidents spread when left unchecked. |
| Learning Objective | Respond to an unauthorised e-wallet transfer: report through official channels and secure the account. |
| Game Feedback | "Report it now and change your MPIN. Speed matters when money is stolen." |
| Source Connection | Application: applies the incident response steps in both sources to a personal e-wallet. Game question GC3. |

### B37
| Category | Details |
|---|---|
| Question ID | B37 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Source | NIST SP 800-12 Rev. 1, Sec. 4.1.1 Fraud and Theft, Social Engineering (pp. 21-22); Cybersecurity Handbook (Greece NCSA), Ch. 7 Malware Protection (pp. 34-36) |
| Question/Scenario | A caller says he is from an online shop's refund team. To send your PHP 1,200 refund to your GCash, he asks you to install "QuickHelp Remote" from a link he texts you, and then to open your GCash app "so he can guide you". **What is the main danger?** |
| Choices | A. The app may use a lot of mobile data<br>B. The app lets the caller see and control your screen, including your OTPs and your e-wallet<br>C. The refund may take longer to arrive<br>D. There is no danger, because he is helping you |
| Correct Answer | **B. The app lets the caller see and control your screen, including your OTPs and your e-wallet** |
| Explanation | This is social engineering: the caller uses a refund to make you act against your own security. The handbook notes that malware spreads through careless behaviour such as installing software from links. A screen-sharing or remote-control app gives the caller a view of every OTP and lets him move your money himself. Real refunds never require you to install an app or open your wallet for someone. |
| Learning Objective | Recognise a remote-access refund scam and why installing the app is dangerous. |
| Game Feedback | "Danger! A remote app hands over your screen, OTPs and wallet. Hang up." |
| Source Connection | Application: combines NIST's social engineering description with the handbook's warning about installing software from links. |

### B38
| Category | Details |
|---|---|
| Question ID | B38 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Source | NIST SP 800-12 Rev. 1, Sec. 4.2.3 Impacts to Personal Privacy of Information Sharing (p. 25); Cybersecurity Handbook (Greece NCSA), Ch. 10, sub-control 10.12 (pp. 43-47) |
| Question/Scenario | A message says it is from your credit card company. **Which of these details, on its own, proves the message is real?** |
| Choices | A. It shows your full name<br>B. It shows the last 4 digits of your card<br>C. Its link opens a page with https:// and a padlock<br>D. None of these proves it on its own |
| Correct Answer | **D. None of these proves it on its own** |
| Explanation | Names and the last 4 card digits are often leaked or shared, and NIST warns that personal information can be used for social engineering. The handbook explains that https and a padlock show a secure connection and a valid certificate, not an honest owner; scam sites can have them too. To be sure, contact the company through its official app or the number on your card. |
| Learning Objective | Understand that familiar details and a padlock do not prove a message is real. |
| Game Feedback | "Correct! Scammers can know your name and card digits and can get a padlock too. Verify through official channels." |
| Source Connection | Application: combines NIST's point on misused personal information with the limits of the handbook's https check. |

### B39
| Category | Details |
|---|---|
| Question ID | B39 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Source | NIST SP 800-12 Rev. 1, Sec. 10.7 Identification and Authentication (pp. 62-63) and Sec. 4.1.3 Malicious Hacker, Criminal Groups (pp. 22-23) |
| Question/Scenario | A stranger offers you PHP 1,000 to "rent" your fully verified e-wallet account for one week. He says he only needs to receive payments from his online buyers. **What is the best response and why?** |
| Choices | A. Accept, because it is easy money<br>B. Refuse; the account is verified under your identity, so any fraud done with it is traced to you, and criminals use such accounts to receive stolen money<br>C. Accept, but change the password after a week<br>D. Accept only if he sends the PHP 1,000 first |
| Correct Answer | **B. Refuse; the account is verified under your identity, so any fraud done with it is traced to you, and criminals use such accounts to receive stolen money** |
| Explanation | NIST explains that identification links activities on a system to a specific person (user accountability). A verified account is tied to your name, so payments from scam victims would lead to you. NIST also notes that criminal groups use phishing and other methods to commit identity theft and online fraud; rented accounts help them hide. |
| Learning Objective | Explain why renting or lending a verified e-wallet account is dangerous. |
| Game Feedback | "Refuse! Your verified account carries your name. If scammers use it, the trail leads to you." |
| Source Connection | Application: applies NIST's user accountability principle and its description of criminal groups to account renting (money mule) offers. |

### B40
| Category | Details |
|---|---|
| Question ID | B40 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Source | Cybersecurity Handbook (Greece NCSA), Ch. 5 User Authentication (pp. 26-28); NIST SP 800-12 Rev. 1, Sec. 10.7 Identification and Authentication (pp. 62-63) |
| Question/Scenario | Rina's e-wallet uses an MPIN and an SMS OTP. She typed both her MPIN and the OTP on a fake "promo" page, and her balance was emptied within a minute. **Why did the OTP not protect her?** |
| Choices | A. OTPs never work<br>B. The scammer used the OTP right away; a second factor protects you only if you never give it away<br>C. Her phone was too old<br>D. The promo page was slow |
| Correct Answer | **B. The scammer used the OTP right away; a second factor protects you only if you never give it away** |
| Explanation | The handbook says two-factor authentication improves security by adding a second proof along with the password. NIST notes that attackers can learn passwords or steal tokens. When Rina typed the OTP on a fake page, the scammer used it immediately on the real app. Never type an OTP anywhere except the official app, and never share it. |
| Learning Objective | Explain the limits of two-factor authentication when the code is given away. |
| Game Feedback | "Exactly! An OTP you hand over is a key you hand over. Keep it to yourself." |
| Source Connection | Application: applies the handbook's 2FA guidance and NIST's note that authenticators can be stolen. |

