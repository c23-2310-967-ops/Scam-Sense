# Scam Sense: Curriculum-Based Question Bank, Set 2 (20 questions)

Twenty game questions (C01-C20) written from the six BSIT / BITCF course syllabi. Every question names its course subject, the exact syllabus topic and, where given, the course outcome (CO). All brands, domains and names are fictional on purpose. These questions are **pending expert validation** (see `ScamSense_Curriculum_Question_Validation_Form_Set2.docx`).

## Curriculum documents used

- Information Assurance in Security 1 (BIT1101), OBE syllabus, AY 2026-2027 (revised July 2026), College of Computer Studies, UPHSL.
- Computer Security (BIT1225/BIT1225L), OBE syllabus, BITCF, College of Computer Studies, UPHSL.
- Social and Professional Issues (BIT2105), OBE syllabus, AY 2026-2027 (revised July 2026), College of Computer Studies, UPHSL.
- Cyber Forensics (BIT2226/BIT2226L), OBE syllabus, BITCF, College of Computer Studies, UPHSL.
- Information Security Policy and Governance (BIT3128), course syllabus, BITCF, College of Computer Studies, UPHSL.
- Advanced Cybersecurity Strategies (BIT4233/BIT4233L), OBE syllabus, BITCF (revised November 2024), College of Computer Studies, UPHSL.

**Problems found in the syllabi (please check with the instructors):**

- **BIT4233:** the course description is about texture mapping and filtering (computer graphics), not cybersecurity. Only the topic table was used.
- **BIT2105:** the course description is about memory addressing and Assembly language (computer organization). Only the topics and course outcomes were used.
- **BIT3128:** several module titles do not match their learning outcomes (e.g., Module 8 "Human Factors" lists audit outcomes; awareness-training outcomes appear under Modules 9 and 16). Questions cite the module whose outcomes they use.

The game shuffles the questions, so they have no fixed room or order. They are grouped below by difficulty only.

## EASY (7)

### C01
| Category | Details |
|---|---|
| Question ID | C01 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Course Subject / Topic | Information Assurance in Security 1 (BIT1101)<br>Principles of Information Assurance (CO1, CO5) |
| Question/Scenario | You sell a used phone online. The buyer sends a screenshot of a PayLite transfer showing PHP 6,500. Later you find out the buyer edited the screenshot: the real transfer was only PHP 65. **Which information assurance principle did the buyer attack?** |
| Choices | A. Confidentiality<br>B. Integrity<br>C. Availability<br>D. Accountability |
| Correct Answer | **B. Integrity** |
| Explanation | Integrity means information is accurate and has not been changed without authorization. The buyer altered the amount in the screenshot, so the information can no longer be trusted. Nothing secret was revealed (confidentiality) and nothing was blocked (availability). |
| Learning Objective | Recognise a scam that attacks the integrity of information. |
| Game Feedback | "Integrity! The screenshot was changed. Always check the transfer in your own app, not in a picture." |
| Curriculum Link | Direct: the topic asks students to explain and apply confidentiality, integrity, availability and the other IA principles. |

### C02
| Category | Details |
|---|---|
| Question ID | C02 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Course Subject / Topic | Information Assurance in Security 1 (BIT1101)<br>Information Assets and Asset Management (CO3) |
| Question/Scenario | A scammer chats with you on Messenger. **Which of these information assets is the MOST valuable to the scammer?** |
| Choices | A. Your phone wallpaper<br>B. The one-time PIN (OTP) your e-wallet just sent you<br>C. Your public profile photo<br>D. Your class schedule |
| Correct Answer | **B. The one-time PIN (OTP) your e-wallet just sent you** |
| Explanation | Asset management means identifying information and judging its value. An OTP has very high value because it lets someone log in or approve a transaction as you. The other items are low value or already public. |
| Learning Objective | Rank personal information assets by their value to an attacker. |
| Game Feedback | "Right! Your OTP is the key to your account. It is worth more to a scammer than anything else here." |
| Curriculum Link | Application: the topic asks students to identify and classify information assets and evaluate their value; here the assets are a student's own. |

### C03
| Category | Details |
|---|---|
| Question ID | C03 |
| Question Type | Scam or Legitimate |
| Difficulty | Easy |
| Course Subject / Topic | Computer Security (BIT1225)<br>Malware and Threats |
| Question/Scenario | **Pop-up while watching on a free movie site:**<br>"WARNING! Your phone has 3 viruses! Your photos will be deleted in 60 seconds. Tap here to download CleanBoost.apk and remove them now." |
| Choices | Scam<br>Legitimate |
| Correct Answer | **Scam** |
| Explanation | A website cannot scan your phone for viruses. The fake countdown creates panic, and the .apk file installed from outside the app store is likely the malware itself. Real anti-malware tools run as installed apps, not as browser pop-ups. |
| Learning Objective | Recognise a fake virus alert that tries to install malware. |
| Game Feedback | "Scam! Websites can't scan your phone. The 'cleaner' is the virus. Close the page." |
| Curriculum Link | Application: the topic covers preventing and detecting malware and the proper use of anti-malware tools. |

### C04
| Category | Details |
|---|---|
| Question ID | C04 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Course Subject / Topic | Computer Security (BIT1225)<br>Operating System Security (system hardening, patch management) |
| Question/Scenario | You keep seeing messages telling you to update your phone. **Which is the safe way to install a system update?** |
| Choices | A. Through Settings > Software update on your phone<br>B. By tapping a link in a text message that says "Update now"<br>C. By downloading an update file from a pop-up on a website<br>D. By installing an update sent by a stranger on Messenger |
| Correct Answer | **A. Through Settings > Software update on your phone** |
| Explanation | Patch management keeps the operating system secure, but updates must come from the official source. Updates found through your phone's own Settings come from the manufacturer. Links in texts, pop-ups and files from strangers are common ways to deliver fake "updates" that are malware. |
| Learning Objective | Install updates only from the official source. |
| Game Feedback | "Correct! Real updates live in your phone's Settings, not in links or pop-ups." |
| Curriculum Link | Application: the topic stresses patch management and secure OS configuration; the question applies it to a student's phone. |

### C05
| Category | Details |
|---|---|
| Question ID | C05 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Course Subject / Topic | Social and Professional Issues (BIT2105)<br>Ethics for IT Users (CO3) |
| Question/Scenario | A post in your class group chat says: "PayLite is giving PHP 1,000 to all students! Share this to 10 groups and claim here: paylite-ayuda.example." **What is the most responsible action?** |
| Choices | A. Share it to 10 groups so your friends also get money<br>B. Do not share it; check PayLite's official page or app, and warn the group if it is fake<br>C. Claim it first, then decide whether to share<br>D. Ignore it, but forward it to your family just in case |
| Correct Answer | **B. Do not share it; check PayLite's official page or app, and warn the group if it is fake** |
| Explanation | Responsible use of social media means not spreading content you have not verified. "Share to 10 groups" posts are built to spread scams quickly. Checking the official source and warning others protects your community. |
| Learning Objective | Apply responsible-use ethics before sharing online offers. |
| Game Feedback | "Responsible choice! Verify before you share. Forwarding a scam makes you part of it." |
| Curriculum Link | Application: the topic covers the ethical responsibilities of IT users in the responsible use of social media and digital resources. |

### C06
| Category | Details |
|---|---|
| Question ID | C06 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Course Subject / Topic | Cyber Forensics (BIT2226)<br>Digital Evidence and Evidence Collection |
| Question/Scenario | You paid an online seller who then blocked you. You want to report it. **What should you keep as evidence?** |
| Choices | A. Nothing; delete the chat so you can forget about it<br>B. Screenshots of the chat and the seller's profile, the payment reference number and the receipt<br>C. Only what you remember about the seller<br>D. A screenshot edited to hide everything except the seller's name |
| Correct Answer | **B. Screenshots of the chat and the seller's profile, the payment reference number and the receipt** |
| Explanation | Digital evidence must be collected and kept complete. Unedited screenshots, profile links, reference numbers and receipts help the bank, the platform or the police trace the scammer. Deleting or editing evidence makes it less useful. |
| Learning Objective | Identify what digital evidence to keep after a scam. |
| Game Feedback | "Exactly! Keep the chat, profile, reference number and receipt, unedited. That is your evidence." |
| Curriculum Link | Application: the topic asks students to differentiate types of digital evidence and apply correct collection protocols. |

### C07
| Category | Details |
|---|---|
| Question ID | C07 |
| Question Type | Multiple Choice |
| Difficulty | Easy |
| Course Subject / Topic | Information Security Policy and Governance (BIT3128)<br>Module 5: Security Controls and Architectures (policy types, e.g., Password Policy) |
| Question/Scenario | Your school's password policy states: "IT staff will never ask for your password." Someone calls, says he is from the school IT office and asks for your password to "fix your account". **What should you do?** |
| Choices | A. Give it, because he says he is from IT<br>B. Refuse, end the call and report it to the IT office through its official contact<br>C. Give only half of your password<br>D. Change your password to something simple so IT can guess it |
| Correct Answer | **B. Refuse, end the call and report it to the IT office through its official contact** |
| Explanation | Security policies tell users what to expect. Because the policy says IT never asks for passwords, any request for one breaks the policy and is a warning sign. Reporting it helps the school warn others. |
| Learning Objective | Use a known security policy to spot an impersonation attempt. |
| Game Feedback | "Right! The policy already told you: IT never asks for your password. Refuse and report." |
| Curriculum Link | Application: Module 5 covers policy types such as the Password Policy; the question shows how a policy helps a user recognise a scam. |

## MEDIUM (7)

### C08
| Category | Details |
|---|---|
| Question ID | C08 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Course Subject / Topic | Information Assurance in Security 1 (BIT1101)<br>Principles of Information Assurance (CO1, CO5) |
| Question/Scenario | When you log in to your e-wallet on a new phone, it sends a one-time PIN (OTP) to your number. **Which information assurance principle does the OTP mainly support?** |
| Choices | A. Availability<br>B. Authentication<br>C. Non-repudiation<br>D. Accountability |
| Correct Answer | **B. Authentication** |
| Explanation | Authentication is proving that you are who you say you are. The OTP proves the person logging in also has your phone. If you give the OTP to someone, they can pass this check as you, which is why scammers ask for it. |
| Learning Objective | Connect OTPs to authentication and explain why they must stay private. |
| Game Feedback | "Authentication! The OTP proves you are you. Share it and someone else becomes 'you'." |
| Curriculum Link | Direct: authentication is one of the IA principles named in the topic. |

### C09
| Category | Details |
|---|---|
| Question ID | C09 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Course Subject / Topic | Information Security Policy and Governance (BIT3128)<br>Module 3: Risk Management and Assessment (technical, administrative and physical controls) |
| Question/Scenario | After a scam, the student council adopts a new rule: "Any request to change where money is sent must be confirmed by a phone call to a known number before payment." **What type of security control is this?** |
| Choices | A. Physical control<br>B. Technical control<br>C. Administrative control<br>D. It is not a security control |
| Correct Answer | **C. Administrative control** |
| Explanation | Administrative controls are policies, rules and procedures that guide what people do. Technical controls use technology (e.g., two-factor authentication), and physical controls protect places and devices (e.g., locks). A verification rule is a procedure, so it is administrative. |
| Learning Objective | Classify a scam-prevention measure as an administrative, technical or physical control. |
| Game Feedback | "Administrative! It's a rule people follow, not a tool or a lock." |
| Curriculum Link | Direct: Module 3 asks students to propose technical, administrative and physical controls for identified risks. |

### C10
| Category | Details |
|---|---|
| Question ID | C10 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Course Subject / Topic | Computer Security (BIT1225)<br>Cryptography; Web and Application Security |
| Question/Scenario | A link opens **https://paylite-rewards-claim.example** with a padlock icon. The page looks exactly like PayLite's login. **What does the padlock prove?** |
| Choices | A. That the site is the real PayLite<br>B. Only that your connection to this site is encrypted; it does not prove who owns it<br>C. That the site is approved by the government<br>D. That the site cannot steal passwords |
| Correct Answer | **B. Only that your connection to this site is encrypted; it does not prove who owns it** |
| Explanation | HTTPS uses encryption to protect data between your device and the website, but anyone, including a scammer, can get a certificate for their own domain. The padlock means "encrypted", not "trustworthy". You must still check that the domain is the real one. |
| Learning Objective | Explain what HTTPS encryption does and does not prove. |
| Game Feedback | "Correct! The padlock locks the connection, but you could be locked in with a scammer. Check the domain." |
| Curriculum Link | Application: the Cryptography topic covers encryption techniques; the question applies them to judging a website. |

### C11
| Category | Details |
|---|---|
| Question ID | C11 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Course Subject / Topic | Computer Security (BIT1225)<br>Network Security (firewalls, IDS/IPS, VPNs) |
| Question/Scenario | At a cafe, you turn on a VPN app. Then you tap a link in a message and type your password on a fake login page. **Did the VPN protect your password?** |
| Choices | A. Yes, a VPN blocks all scams<br>B. No; the VPN encrypts your connection, but you still sent your password to the scammer's page<br>C. Yes, because the cafe Wi-Fi was also protected<br>D. No, because VPNs do not encrypt anything |
| Correct Answer | **B. No; the VPN encrypts your connection, but you still sent your password to the scammer's page** |
| Explanation | A VPN creates an encrypted tunnel that protects your traffic from people on the same network. It does not check whether the website you visit is honest. If you type your password into a phishing page, it reaches the scammer through the tunnel. |
| Learning Objective | Explain what a VPN protects against and what it does not. |
| Game Feedback | "Right! A VPN guards the road, not the destination. A fake page still gets your password." |
| Curriculum Link | Direct: the topic covers the role of VPNs in network security. |

### C12
| Category | Details |
|---|---|
| Question ID | C12 |
| Question Type | Scam or Legitimate |
| Difficulty | Medium |
| Course Subject / Topic | Cyber Forensics (BIT2226)<br>Mobile Device Forensics |
| Question/Scenario | **SMS in the same thread as your real PayLite OTP messages, sender name "PayLite":**<br>"Your PayLite account is temporarily locked due to suspicious login. Verify within 2 hours: paylite-verify-ph.example" |
| Choices | Scam<br>Legitimate |
| Correct Answer | **Scam** |
| Explanation | Sender names on text messages can be faked (spoofed), so a message can appear in the same thread as real ones. The link is not PayLite's official domain, and the deadline creates pressure. Check your account by opening the official app yourself. |
| Learning Objective | Understand that an SMS sender name is not proof of who sent it. |
| Game Feedback | "Scam! Sender names can be faked, even in your real thread. Open the official app, not the link." |
| Curriculum Link | Adaptation: mobile device forensics analyses phone messages; the question uses the investigator's view that a sender name alone is not reliable evidence. |

### C13
| Category | Details |
|---|---|
| Question ID | C13 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Course Subject / Topic | Social and Professional Issues (BIT2105)<br>Data Privacy Act (CO4) |
| Question/Scenario | An online "scholarship" form asks for: (1) full name, (2) school and course, (3) a photo of your ID front and back, (4) a selfie holding your ID, and (5) your ATM PIN. **Under the Data Privacy Act's principle of proportionality, which request is clearly unjustified?** |
| Choices | A. Full name<br>B. School and course<br>C. ATM PIN<br>D. None; scholarships may ask for anything |
| Correct Answer | **C. ATM PIN** |
| Explanation | The Data Privacy Act of 2012 (RA 10173) requires personal data collected to be adequate and not excessive for its purpose (proportionality). No legitimate scholarship needs your ATM PIN. Asking for IDs plus a selfie holding your ID is also a warning sign of identity theft. |
| Learning Objective | Apply the Data Privacy Act to spot a form that collects excessive personal data. |
| Game Feedback | "Correct! No scholarship needs your PIN. Asking for it breaks proportionality and is a scam sign." |
| Curriculum Link | Direct: the topic asks students to explain the principles of the Data Privacy Act of 2012 and apply its requirements. |

### C14
| Category | Details |
|---|---|
| Question ID | C14 |
| Question Type | Multiple Choice |
| Difficulty | Medium |
| Course Subject / Topic | Information Security Policy and Governance (BIT3128)<br>Module 6: Incident Response and Business Continuity Planning (incident response phases) |
| Question/Scenario | Your Facebook account starts sending scam links to your friends. You change your password and log out of all devices to stop it spreading. **Which incident response phase is this?** |
| Choices | A. Preparation<br>B. Containment<br>C. Recovery<br>D. Post-incident activity |
| Correct Answer | **B. Containment** |
| Explanation | Containment means stopping an incident from spreading or causing more damage. Changing the password and ending all sessions stops the attacker from sending more links. Recovery comes next (restoring your account), and post-incident activity is learning from it. |
| Learning Objective | Identify the containment phase of incident response. |
| Game Feedback | "Containment! First stop the damage from spreading, then recover." |
| Curriculum Link | Direct: Module 6 asks students to outline the phases of incident response (preparation, detection, containment, eradication, recovery, post-incident activity). |

## HARD (6)

### C15
| Category | Details |
|---|---|
| Question ID | C15 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Course Subject / Topic | Information Assurance in Security 1 (BIT1101)<br>Vulnerabilities and Risk Management (CO3, CO4) |
| Question/Scenario | The org treasurer turns on two-factor authentication and adds a rule that two officers must approve every fund transfer. **Which risk treatment strategy is this?** |
| Choices | A. Risk avoidance<br>B. Risk mitigation (reduction)<br>C. Risk transfer<br>D. Risk acceptance |
| Correct Answer | **B. Risk mitigation (reduction)** |
| Explanation | Mitigation reduces the likelihood or impact of a risk with controls. The org still uses online transfers (not avoidance), does not pass the risk to someone else such as an insurer (not transfer), and does not simply live with it (not acceptance). |
| Learning Objective | Classify a scam-prevention measure by risk treatment strategy. |
| Game Feedback | "Mitigation! The risk is still there, but the controls make it much smaller." |
| Curriculum Link | Direct: the topic asks students to conduct a basic risk assessment and recommend appropriate risk treatment strategies. |

### C16
| Category | Details |
|---|---|
| Question ID | C16 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Course Subject / Topic | Cyber Forensics (BIT2226)<br>Network Forensics and Cybercrime Investigation |
| Question/Scenario | An email shows **From: registrar@yourschool.edu.example**. When you open the full email details, you see **Reply-To: registrar.office@freemail.example** and **SPF: fail**. **What does this most likely mean?** |
| Choices | A. The registrar is using a backup address<br>B. The sender address was spoofed, and any reply would go to the scammer<br>C. The email is safe because the From address is correct<br>D. Your email app has an error |
| Correct Answer | **B. The sender address was spoofed, and any reply would go to the scammer** |
| Explanation | The visible From address can be forged. A failed SPF check means the sending server is not authorised to send for that domain, and a Reply-To pointing to a free email account sends your reply to someone else. Investigators read these header details to trace fake messages. |
| Learning Objective | Read basic email header details to detect sender spoofing. |
| Game Feedback | "Spoofed! The From line lied, but the headers told the truth." |
| Curriculum Link | Application: the topic covers investigating network-related cybercrimes; email header analysis is a basic network forensic technique. |

### C17
| Category | Details |
|---|---|
| Question ID | C17 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Course Subject / Topic | Social and Professional Issues (BIT2105)<br>Ethics for IT Workers (CO3); Professional Organization and ACM Code of Ethics (CO5) |
| Question/Scenario | You work as a student assistant at the school IT help desk. A caller says he is the Dean, angrily demands that you reset his email password **now** and send it to his "new number", and says there is no time for the usual ID check. **What is the ethical and professional response?** |
| Choices | A. Reset it right away, because he is the Dean<br>B. Politely follow the verification procedure anyway and escalate to your supervisor if he refuses<br>C. Give him your own login instead<br>D. Hang up and tell no one |
| Correct Answer | **B. Politely follow the verification procedure anyway and escalate to your supervisor if he refuses** |
| Explanation | IT professionals have a duty to protect the systems and data entrusted to them, even under pressure from someone claiming authority. Pretending to be a senior official is a common social engineering trick. Following procedure and escalating protects the real Dean and the school. |
| Learning Objective | Apply professional ethics when pressured by someone claiming authority. |
| Game Feedback | "Professional move! Real authority can wait for verification. Scammers can't." |
| Curriculum Link | Application: the topics cover the ethical responsibilities of IT professionals in the workplace and the ACM Code of Ethics. |

### C18
| Category | Details |
|---|---|
| Question ID | C18 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Course Subject / Topic | Advanced Cybersecurity Strategies (BIT4233)<br>Secure Network Design (zero-trust model) |
| Question/Scenario | The org president's real Messenger account sends you, the treasurer: "Send PHP 8,000 to this new account now for the venue. I'm in a meeting, can't call." **Using the zero-trust idea "never trust, always verify", what should you do?** |
| Choices | A. Send it, because the message came from the president's real account<br>B. Verify the request through a separate known channel (call or meet the president) before sending anything<br>C. Send half now and half later<br>D. Ask the president to send a selfie in the same chat |
| Correct Answer | **B. Verify the request through a separate known channel (call or meet the president) before sending anything** |
| Explanation | Zero trust means no request is trusted just because of where it comes from, even a real, familiar account, since accounts can be hacked. Each request must be verified. A check in the same chat is not enough because the attacker controls that chat. |
| Learning Objective | Apply the zero-trust principle to a payment request from a familiar account. |
| Game Feedback | "Zero trust in action! A real account can still be hacked. Verify outside the chat." |
| Curriculum Link | Adaptation: the zero-trust model is taught for network design; the question applies its core principle to a payment request. |

### C19
| Category | Details |
|---|---|
| Question ID | C19 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Course Subject / Topic | Advanced Cybersecurity Strategies (BIT4233)<br>Cloud Security (identity management, SaaS) |
| Question/Scenario | A free app called "StudyHelper AI" sends you to the **real** Google sign-in page. After you sign in, it asks permission to "Read, send and delete all your email" and "See and edit all your Google Drive files". **What is the main risk, and what should you do?** |
| Choices | A. No risk, because the sign-in page is real Google<br>B. The app gets ongoing access to your email and files without needing your password; deny the request and do not use the app<br>C. The only risk is that the app is slow<br>D. Accept, then change your password later to undo it |
| Correct Answer | **B. The app gets ongoing access to your email and files without needing your password; deny the request and do not use the app** |
| Explanation | This is consent (OAuth) phishing. The sign-in page is real, but you are granting a third-party app an access token to your cloud data. Changing your password does not always cancel this access; it must be removed in your account's connected-apps settings. A study app does not need to send or delete your email. |
| Learning Objective | Recognise excessive app permission requests in cloud accounts. |
| Game Feedback | "Correct! The login was real, but the permissions were the trap. Deny apps that ask for too much." |
| Curriculum Link | Application: the topic covers identity management in SaaS cloud environments; app permissions are part of cloud identity management. |

### C20
| Category | Details |
|---|---|
| Question ID | C20 |
| Question Type | Multiple Choice |
| Difficulty | Hard |
| Course Subject / Topic | Advanced Cybersecurity Strategies (BIT4233)<br>Advanced Pen Testing (reconnaissance); APT Defense (TTPs) |
| Question/Scenario | You receive an email that mentions your org's name, your adviser's name and next week's seminar, then asks you to "confirm your attendance" by logging in through a link. All these details are on your org's public Facebook page. **What attacker technique made this email so convincing?** |
| Choices | A. Random spam sent to millions of people<br>B. Reconnaissance: collecting public information to write a targeted (spear) phishing email<br>C. A computer virus already on your phone<br>D. A software bug in your email app |
| Correct Answer | **B. Reconnaissance: collecting public information to write a targeted (spear) phishing email** |
| Explanation | Reconnaissance is the first step of an attack: gathering information about the target. Attackers use public posts to make spear phishing emails look personal and believable. Correct details do not prove an email is genuine; verify through official channels. |
| Learning Objective | Explain how public information is used to build spear phishing. |
| Game Feedback | "Reconnaissance! Scammers read your public posts too. Details don't equal trust." |
| Curriculum Link | Adaptation: reconnaissance is taught as a penetration-testing and APT technique; the question shows students how it is used against them. |

