# Scam Sense: Source-Based Question Bank (20 questions)

Twenty game questions written from two published sources. Every question cites the section and printed page numbers it is based on. All brands, domains and names are fictional on purpose. These questions are **pending expert validation** (see `ScamSense_Source_Question_Validation_Form.docx`).

## Sources

- Nieles, M., Dempsey, K., & Pillitteri, V. Y. (2017). *An introduction to information security* (NIST Special Publication 800-12, Rev. 1). National Institute of Standards and Technology. https://doi.org/10.6028/NIST.SP.800-12r1
- National Cybersecurity Authority. (2021). *Cybersecurity handbook* (English version). Hellenic Republic, Ministry of Digital Governance. https://cyber.gov.gr/wp-content/uploads/2025/03/Cybersecurity-Handbook-English-version-compressed.pdf

## Room distribution

| Room | Questions | Difficulty |
|---|---|---|
| Room 1: The First Case | B01, B02, B03, B04 | 4 Easy |
| Room 2: The Investigation | B05, B06, B07, B08 | 3 Easy, 1 Medium |
| Room 3: The Digital Trap | B09, B10, B11, B12 | 4 Medium |
| Room 4: Digital Forensics Lab | B13, B14, B15, B16 | 2 Medium, 2 Hard |
| Room 5: The Compromised Campus Network | B17, B18, B19, B20 | 4 Hard |

## EASY (7)

### B01
| Category | Details |
|---|---|
| Question ID | B01 |
| Room | Room 1: The First Case |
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
| Room | Room 1: The First Case |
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
| Room | Room 1: The First Case |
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
| Room | Room 1: The First Case |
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
| Room | Room 2: The Investigation |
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
| Room | Room 2: The Investigation |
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
| Room | Room 2: The Investigation |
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

## MEDIUM (7)

### B08
| Category | Details |
|---|---|
| Question ID | B08 |
| Room | Room 2: The Investigation |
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
| Room | Room 3: The Digital Trap |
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
| Room | Room 3: The Digital Trap |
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
| Room | Room 3: The Digital Trap |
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
| Room | Room 3: The Digital Trap |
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
| Room | Room 4: Digital Forensics Lab |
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
| Room | Room 4: Digital Forensics Lab |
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

## HARD (6)

### B15
| Category | Details |
|---|---|
| Question ID | B15 |
| Room | Room 4: Digital Forensics Lab |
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
| Room | Room 4: Digital Forensics Lab |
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
| Room | Room 5: The Compromised Campus Network |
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
| Room | Room 5: The Compromised Campus Network |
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
| Room | Room 5: The Compromised Campus Network |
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
| Room | Room 5: The Compromised Campus Network |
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

